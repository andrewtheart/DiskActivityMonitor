using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using DiskActivityMonitor.Core.Collection;
using DiskActivityMonitor.Core.Configuration;
using DiskActivityMonitor.Core.Models;

namespace DiskActivityMonitor.Core.Data;

public sealed record SuspendedProcessState(
    string Name,
    DateTime SuspendedUtc,
    string? ExecutablePath,
    IReadOnlyList<ProcessControl.ProcessIdentity> ProcessIdentities,
    DateTime? ResumeAtUtc = null,
    SuspendSource Source = SuspendSource.Manual)
{
    /// <summary>True when the suspension has a scheduled end that has already passed.</summary>
    public bool IsDue(DateTime nowUtc) => ResumeAtUtc is DateTime due && due <= nowUtc;

    /// <summary>The later of two resume times, where null means "until the user resumes it".</summary>
    public static DateTime? LaterResumeTime(DateTime? current, DateTime? requested)
        => current is DateTime currentUtc && requested is DateTime requestedUtc
            ? (currentUtc >= requestedUtc ? currentUtc : requestedUtc)
            : null;

    /// <summary>
    /// Keeps one identity per PID. Two recorded identities share a PID only when the older process
    /// exited and Windows reused the PID, so the most recently created one is the one still running.
    /// </summary>
    public static IReadOnlyList<ProcessControl.ProcessIdentity> OnePerProcessId(
        IEnumerable<ProcessControl.ProcessIdentity> identities)
        => identities
            .GroupBy(identity => identity.ProcessId)
            .Select(group => group.MaxBy(identity => identity.CreationTimeFileTimeUtc)!)
            .ToList();

    /// <summary>
    /// Folds the rows recorded for one process name into a single hold: the oldest row's name,
    /// suspension time and origin, every identity, and the latest resume time.
    /// </summary>
    internal static SuspendedProcessState? Merge(IReadOnlyList<SuspendedProcessState> rows)
    {
        if (rows.Count <= 1)
            return rows.FirstOrDefault();

        var oldest = rows.MinBy(row => row.SuspendedUtc)!;
        return oldest with
        {
            ExecutablePath = rows.All(row => string.Equals(row.ExecutablePath, oldest.ExecutablePath, StringComparison.OrdinalIgnoreCase))
                ? oldest.ExecutablePath
                : null,
            ProcessIdentities = OnePerProcessId(rows.SelectMany(row => row.ProcessIdentities)),
            ResumeAtUtc = rows.Skip(1).Aggregate(rows[0].ResumeAtUtc, (later, row) => LaterResumeTime(later, row.ResumeAtUtc)),
        };
    }
}

public readonly record struct MonitoringCoverage(int MonitoredMinutes, int RequestedMinutes)
{
    public double Fraction => RequestedMinutes <= 0
        ? 0
        : Math.Clamp((double)MonitoredMinutes / RequestedMinutes, 0, 1);

    public double Percent => Fraction * 100;
}

/// <summary>
/// How the collector attributes I/O to processes, since when, and what interrupted the previous
/// mode (null after a normal collector start).
/// </summary>
public sealed record ProcessAttributionStatus(string Mode, DateTime SinceUtc, string? Interruption);

/// <summary>
/// The result of recording a disk scan: the attached drives as stored, ordered by disk number, and
/// the disk numbers of drives the scan could not resolve (nothing was read about them and their
/// counter instance did not match a recorded drive), which are neither recorded nor sampled.
/// </summary>
public sealed record DiskRegistration(List<DiskInfo> Attached, IReadOnlyList<int> UnresolvedDiskNumbers);

/// <summary>
/// Thin SQLite repository shared by the collector (writer) and tray app (reader).
/// Uses WAL mode so a single writer and multiple readers coexist without blocking.
/// All timestamps are stored as Unix seconds (UTC).
/// </summary>
public sealed class MonitorRepository
{
    private readonly string _connectionString;
    private readonly bool _readOnly;

    public MonitorRepository(string? databasePath = null, bool readOnly = false)
    {
        Paths.EnsureCreated();
        _readOnly = readOnly;
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath ?? Paths.DatabasePath,
            Mode = readOnly ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            Pooling = true,
        };
        _connectionString = builder.ToString();
    }

    private SqliteConnection Open()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var pragma = conn.CreateCommand();
        pragma.CommandText = _readOnly
            ? "PRAGMA query_only=ON; PRAGMA busy_timeout=5000;"
            // wal_autocheckpoint folds the WAL back into the main DB every ~1000 pages on write;
            // the collector also runs an explicit TRUNCATE checkpoint periodically (see Checkpoint).
            : "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=5000; PRAGMA wal_autocheckpoint=1000;";
        pragma.ExecuteNonQuery();
        return conn;
    }

    public void EnsureSchema()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS disks(
                disk_id TEXT PRIMARY KEY,
                instance_name TEXT,
                friendly_name TEXT,
                volumes TEXT,
                media_type INTEGER,
                size_bytes INTEGER,
                serial TEXT,
                first_seen_utc INTEGER,
                last_seen_utc INTEGER
            );

            CREATE TABLE IF NOT EXISTS disk_minute(
                ts_min INTEGER NOT NULL,
                disk_id TEXT NOT NULL,
                read_bytes INTEGER NOT NULL,
                write_bytes INTEGER NOT NULL,
                PRIMARY KEY(ts_min, disk_id)
            );
            CREATE INDEX IF NOT EXISTS ix_disk_minute_disk_ts ON disk_minute(disk_id, ts_min);

            CREATE TABLE IF NOT EXISTS disk_live(
                ts_utc_ms INTEGER NOT NULL,
                disk_id TEXT NOT NULL,
                elapsed_ms INTEGER NOT NULL,
                read_bytes INTEGER NOT NULL,
                write_bytes INTEGER NOT NULL,
                PRIMARY KEY(ts_utc_ms, disk_id)
            );
            CREATE INDEX IF NOT EXISTS ix_disk_live_disk_ts ON disk_live(disk_id, ts_utc_ms);

            CREATE TABLE IF NOT EXISTS proc_minute(
                ts_min INTEGER NOT NULL,
                name TEXT NOT NULL,
                read_bytes INTEGER NOT NULL,
                write_bytes INTEGER NOT NULL,
                PRIMARY KEY(ts_min, name)
            );
            CREATE INDEX IF NOT EXISTS ix_proc_minute_ts ON proc_minute(ts_min);

            CREATE TABLE IF NOT EXISTS proc_file_minute(
                ts_min INTEGER NOT NULL,
                name TEXT NOT NULL,
                path TEXT NOT NULL,
                kind INTEGER NOT NULL,
                read_bytes INTEGER NOT NULL,
                write_bytes INTEGER NOT NULL,
                PRIMARY KEY(ts_min, name, path)
            );
            CREATE INDEX IF NOT EXISTS ix_proc_file_minute_name_ts ON proc_file_minute(name, ts_min);

            CREATE TABLE IF NOT EXISTS collector_minute(
                ts_min INTEGER PRIMARY KEY
            );

            -- Small named facts the collector publishes for the tray and CLI, such as the active
            -- per-process attribution mode.
            CREATE TABLE IF NOT EXISTS collector_state(
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL,
                updated_utc INTEGER NOT NULL
            );

            -- Minutes in which an attached disk went unmeasured for at least one sampling interval
            -- (its counters failed or were not bound), so its missing readings are not taken as idle time.
            CREATE TABLE IF NOT EXISTS disk_gap_minute(
                disk_id TEXT NOT NULL,
                ts_min INTEGER NOT NULL,
                PRIMARY KEY(disk_id, ts_min)
            );
            CREATE INDEX IF NOT EXISTS ix_disk_gap_minute_ts ON disk_gap_minute(ts_min);

            CREATE TABLE IF NOT EXISTS alerts(
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                ts_utc INTEGER NOT NULL,
                severity INTEGER NOT NULL,
                rule_key TEXT NOT NULL,
                title TEXT NOT NULL,
                message TEXT NOT NULL,
                value REAL NOT NULL,
                threshold REAL NOT NULL,
                acknowledged INTEGER NOT NULL DEFAULT 0
            );
            CREATE INDEX IF NOT EXISTS ix_alerts_ts ON alerts(ts_utc);
            CREATE INDEX IF NOT EXISTS ix_alerts_rule ON alerts(rule_key, ts_utc);

            CREATE TABLE IF NOT EXISTS process_snoozes(
                name TEXT PRIMARY KEY,
                until_utc INTEGER NOT NULL
            );

            CREATE TABLE IF NOT EXISTS global_snooze(
                id INTEGER PRIMARY KEY,
                until_utc INTEGER NOT NULL
            );

            CREATE TABLE IF NOT EXISTS alert_snoozes(
                rule_key TEXT PRIMARY KEY,
                until_utc INTEGER NOT NULL
            );

            CREATE TABLE IF NOT EXISTS suspended_processes(
                name TEXT PRIMARY KEY,
                suspended_utc INTEGER NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();

        // Migrate older databases that predate later columns.
        EnsureColumn(conn, "disks", "wear_percent", "INTEGER");
        EnsureColumn(conn, "disks", "life_write_bytes", "INTEGER");
        EnsureColumn(conn, "disks", "life_read_bytes", "INTEGER");
        // The collector, tray and CLI can all upgrade one database at once, so the identity columns are
        // checked, added and backfilled inside one write transaction.
        using (var tx = conn.BeginTransaction(deferred: false))
        {
            EnsureColumn(conn, "disks", "unique_id", "TEXT", tx);
            if (EnsureColumn(conn, "disks", "device_number", "INTEGER", tx))
            {
                // Rows written before drive identities were stored are keyed by the Windows disk number
                // the drive had then. Until the collector's next scan binds them to identities, they
                // keep meaning what they did.
                using var backfill = conn.CreateCommand();
                backfill.Transaction = tx;
                backfill.CommandText = """
                    UPDATE disks SET device_number = CAST(disk_id AS INTEGER)
                    WHERE disk_id <> '' AND disk_id NOT GLOB '*[^0-9]*' AND length(disk_id) <= 9;
                    """;
                backfill.ExecuteNonQuery();
            }
            tx.Commit();
        }
        EnsureColumn(conn, "suspended_processes", "executable_path", "TEXT");
        EnsureColumn(conn, "suspended_processes", "process_identities", "TEXT");
        EnsureColumn(conn, "suspended_processes", "resume_at_utc", "INTEGER");
        EnsureColumn(conn, "suspended_processes", "source", "INTEGER");
    }

    /// <summary>Adds <paramref name="column"/> when the table lacks it, and returns true if it did.</summary>
    private static bool EnsureColumn(SqliteConnection conn, string table, string column, string definition, SqliteTransaction? tx = null)
    {
        using var check = conn.CreateCommand();
        check.Transaction = tx;
        check.CommandText = $"PRAGMA table_info({table});";
        using (var r = check.ExecuteReader())
        {
            while (r.Read())
                if (string.Equals(r.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                    return false;
        }
        using var alter = conn.CreateCommand();
        alter.Transaction = tx;
        alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {definition};";
        alter.ExecuteNonQuery();
        return true;
    }

    private static long ToUnix(DateTime utc) => new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeSeconds();
    private static DateTime FromUnix(long s) => DateTimeOffset.FromUnixTimeSeconds(s).UtcDateTime;

    // ---------------------------------------------------------------- Disks

    /// <summary>
    /// Writes disk records under the ids they carry. A record without a <see cref="DiskInfo.DeviceNumber"/>
    /// is taken to be attached at its numeric id, as every record was before drive identities were
    /// stored. The collector records scans with <see cref="RegisterDetectedDisks"/> instead.
    /// </summary>
    public void UpsertDisks(IEnumerable<DiskInfo> disks)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        foreach (var d in disks)
        {
            int? deviceNumber = d.DeviceNumber
                ?? (int.TryParse(d.DiskId, NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? number : null);
            WriteDisk(conn, tx, d, d.DiskId, deviceNumber, d.UniqueId, metadataKnown: true, ToUnix(DateTime.UtcNow));
        }
        tx.Commit();
    }

    /// <summary>
    /// Records the drives a scan found, under persistent ids that follow each physical drive rather
    /// than its Windows disk number (see <see cref="DiskIdentityResolver"/>). Every other drive is
    /// marked not attached. A unique id found to belong to more than one drive is dropped from every
    /// row: it names a bridge or enclosure, not a drive. <paramref name="reservedIdentities"/> are the
    /// drives per-drive settings were saved for (<see cref="AppConfig.DiskIdentities"/>): an id the
    /// database does not hold goes back to the same drive and never to another one, so settings kept
    /// across a new database still follow their drives. Returns the attached drives as stored,
    /// ordered by disk number, and the disk numbers the scan could not resolve.
    /// </summary>
    public DiskRegistration RegisterDetectedDisks(
        IReadOnlyList<DiskInfo> detected,
        DateTime? nowUtc = null,
        IReadOnlyDictionary<string, DiskIdentity>? reservedIdentities = null)
    {
        ArgumentNullException.ThrowIfNull(detected);
        if (detected.Select(disk => disk.DeviceNumber).Any(number => number is null)
            || detected.Select(disk => disk.DeviceNumber).Distinct().Count() != detected.Count)
            throw new ArgumentException("Every detected disk needs its own Windows disk number.", nameof(detected));

        long now = ToUnix(nowUtc ?? DateTime.UtcNow);
        using var conn = Open();
        using var tx = conn.BeginTransaction(deferred: false);
        var resolution = DiskIdentityResolver.Resolve(ReadKnownDisks(conn, tx, reservedIdentities), detected);

        // A drive this scan did not find is no longer attached, and two attached drives never share a number.
        using (var detach = conn.CreateCommand())
        {
            detach.Transaction = tx;
            detach.CommandText = "UPDATE disks SET device_number = NULL WHERE device_number IS NOT NULL;";
            detach.ExecuteNonQuery();
        }
        foreach (string shared in resolution.SharedUniqueIds)
        {
            using var demote = conn.CreateCommand();
            demote.Transaction = tx;
            demote.CommandText = "UPDATE disks SET unique_id = NULL WHERE unique_id = $uid COLLATE NOCASE;";
            demote.Parameters.AddWithValue("$uid", shared);
            demote.ExecuteNonQuery();
        }
        foreach (var assignment in resolution.Assignments)
        {
            if (assignment.DiskId is not string diskId)
                continue;
            var disk = assignment.Detected;
            WriteDisk(conn, tx, disk, diskId, disk.DeviceNumber,
                assignment.IdentityConfirmed ? disk.UniqueId.Trim() : null, disk.HasStorageMetadata, now);
        }

        var attached = ReadDisks(conn, tx, "WHERE device_number IS NOT NULL ORDER BY device_number");
        tx.Commit();
        return new DiskRegistration(
            attached,
            resolution.Assignments.Where(assignment => assignment.DiskId is null)
                .Select(assignment => assignment.Detected.DeviceNumber!.Value)
                .ToList());
    }

    /// <summary>
    /// The persistent id <see cref="RegisterDetectedDisks"/> would record each detected drive under, by
    /// Windows disk number, without recording anything. Drives the scan could not resolve are left out.
    /// </summary>
    public Dictionary<int, string> FindDiskIds(
        IReadOnlyList<DiskInfo> detected,
        IReadOnlyDictionary<string, DiskIdentity>? reservedIdentities = null)
    {
        ArgumentNullException.ThrowIfNull(detected);
        using var conn = Open();
        return DiskIdentityResolver.Resolve(ReadKnownDisks(conn, null, reservedIdentities), detected)
            .Assignments
            .Where(assignment => assignment.DiskId is not null)
            .ToDictionary(assignment => assignment.Detected.DeviceNumber!.Value, assignment => assignment.DiskId!);
    }

    /// <summary>The recorded drives, and the ids <paramref name="reservedIdentities"/> hold for drives the database does not.</summary>
    private static List<KnownDisk> ReadKnownDisks(
        SqliteConnection conn,
        SqliteTransaction? tx,
        IReadOnlyDictionary<string, DiskIdentity>? reservedIdentities)
    {
        var known = new List<KnownDisk>();
        using (var read = conn.CreateCommand())
        {
            read.Transaction = tx;
            read.CommandText = "SELECT disk_id, unique_id, device_number, serial, size_bytes, last_seen_utc, friendly_name, instance_name FROM disks;";
            using var r = read.ExecuteReader();
            while (r.Read())
            {
                known.Add(new KnownDisk(
                    r.GetString(0),
                    r.IsDBNull(1) ? null : r.GetString(1),
                    r.IsDBNull(2) ? null : r.GetInt32(2),
                    r.IsDBNull(3) ? "" : r.GetString(3),
                    r.IsDBNull(4) ? 0 : r.GetInt64(4),
                    r.IsDBNull(5) ? 0 : r.GetInt64(5),
                    r.IsDBNull(6) ? "" : r.GetString(6),
                    r.IsDBNull(7) ? "" : r.GetString(7)));
            }
        }
        var recordedIds = known.Select(row => row.DiskId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (diskId, identity) in reservedIdentities ?? new Dictionary<string, DiskIdentity>())
        {
            if (!string.IsNullOrWhiteSpace(diskId) && identity is not null && !recordedIds.Contains(diskId))
                known.Add(new KnownDisk(diskId.Trim(), identity.UniqueId, null, identity.Serial ?? "", identity.SizeBytes, 0, identity.Model ?? ""));
        }
        return known;
    }

    /// <summary>
    /// Upserts one disk row. <paramref name="metadataKnown"/> is false when the scan read nothing
    /// about the drive from Windows storage: the row may be another drive's, so its stored name,
    /// media type, size, serial and the device-reported wear and lifetime totals are all kept. A
    /// field Windows left blank (no serial, zero size, no name) never erases a stored value either,
    /// because those values are what tells a replacement apart. A drive that was not asked for SMART
    /// data (<see cref="DiskInfo.SmartNotRead"/>) keeps its stored wear.
    /// </summary>
    private static void WriteDisk(
        SqliteConnection conn,
        SqliteTransaction tx,
        DiskInfo d,
        string diskId,
        int? deviceNumber,
        string? uniqueId,
        bool metadataKnown,
        long now)
    {
        long? lifeWritten = d.LifetimeBytesWritten;
        long? lifeRead = d.LifetimeBytesRead;
        bool clearWritten = false, clearRead = false;
        if (metadataKnown && d.LifetimeFromAtaAttributes && (lifeWritten is not null || lifeRead is not null))
        {
            var (observedRead, observedWritten) = ReadRecordedTotals(conn, tx, diskId);
            if (IsImplausibleAtaLifetime(lifeWritten, observedWritten))
            {
                lifeWritten = null;
                clearWritten = true;
            }
            if (IsImplausibleAtaLifetime(lifeRead, observedRead))
            {
                lifeRead = null;
                clearRead = true;
            }
        }

        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO disks(disk_id, instance_name, friendly_name, volumes, media_type, size_bytes, serial, wear_percent, life_write_bytes, life_read_bytes, unique_id, device_number, first_seen_utc, last_seen_utc)
            VALUES($id, $inst, $name, $vol, $media, $size, $serial, $wear, $lifew, $lifer, $uid, $dev, $now, $now)
            ON CONFLICT(disk_id) DO UPDATE SET
                instance_name = excluded.instance_name,
                friendly_name = CASE WHEN $meta = 1 AND excluded.friendly_name <> '' THEN excluded.friendly_name ELSE disks.friendly_name END,
                volumes       = excluded.volumes,
                media_type    = CASE WHEN $meta = 1 THEN excluded.media_type ELSE disks.media_type END,
                size_bytes    = CASE WHEN $meta = 1 AND excluded.size_bytes > 0 THEN excluded.size_bytes ELSE disks.size_bytes END,
                serial        = CASE WHEN $meta = 1 AND ($serialUsable = 1 OR COALESCE(disks.serial, '') = '') THEN excluded.serial ELSE disks.serial END,
                wear_percent  = CASE WHEN $meta = 1 AND $smart = 1 THEN excluded.wear_percent ELSE disks.wear_percent END,
                life_write_bytes = CASE WHEN $meta = 1 AND $clearw = 1 THEN NULL
                                        WHEN $meta = 1 THEN COALESCE(excluded.life_write_bytes, disks.life_write_bytes)
                                        ELSE disks.life_write_bytes END,
                life_read_bytes  = CASE WHEN $meta = 1 AND $clearr = 1 THEN NULL
                                        WHEN $meta = 1 THEN COALESCE(excluded.life_read_bytes, disks.life_read_bytes)
                                        ELSE disks.life_read_bytes END,
                unique_id     = COALESCE(excluded.unique_id, disks.unique_id),
                device_number = excluded.device_number,
                last_seen_utc = excluded.last_seen_utc;
            """;
        cmd.Parameters.AddWithValue("$id", diskId);
        cmd.Parameters.AddWithValue("$inst", d.InstanceName);
        cmd.Parameters.AddWithValue("$name", d.FriendlyName);
        cmd.Parameters.AddWithValue("$vol", d.Volumes);
        cmd.Parameters.AddWithValue("$media", (int)d.MediaType);
        cmd.Parameters.AddWithValue("$size", d.SizeBytes);
        cmd.Parameters.AddWithValue("$serial", d.SerialNumber);
        cmd.Parameters.AddWithValue("$serialUsable", DiskIdentityResolver.IsUsableSerial(d.SerialNumber) ? 1 : 0);
        cmd.Parameters.AddWithValue("$wear", (object?)d.WearPercent ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$lifew", (object?)lifeWritten ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$lifer", (object?)lifeRead ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$clearw", clearWritten ? 1 : 0);
        cmd.Parameters.AddWithValue("$clearr", clearRead ? 1 : 0);
        cmd.Parameters.AddWithValue("$uid", string.IsNullOrWhiteSpace(uniqueId) ? DBNull.Value : uniqueId);
        cmd.Parameters.AddWithValue("$dev", (object?)deviceNumber ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$meta", metadataKnown ? 1 : 0);
        cmd.Parameters.AddWithValue("$smart", d.SmartNotRead ? 0 : 1);
        cmd.Parameters.AddWithValue("$now", now);
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// ATA attributes 241/242 are read as 512-byte LBAs, but some vendors count them in 32 MiB or GiB
    /// units, which makes the total thousands to millions of times too small. A drive's lifetime total
    /// cannot be less than what this monitor recorded for it, so one below half of that (headroom for
    /// drives that update the attribute lazily) is in other units and is not used.
    /// </summary>
    internal static bool IsImplausibleAtaLifetime(long? claimedBytes, long recordedBytes)
        => claimedBytes is long claimed && claimed < recordedBytes / 2;

    /// <summary>Bytes the monitor recorded for a drive across all retained history.</summary>
    private static (long Read, long Written) ReadRecordedTotals(SqliteConnection conn, SqliteTransaction tx, string diskId)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT COALESCE(SUM(read_bytes), 0), COALESCE(SUM(write_bytes), 0) FROM disk_minute WHERE disk_id = $id;";
        cmd.Parameters.AddWithValue("$id", diskId);
        using var r = cmd.ExecuteReader();
        r.Read();
        return (r.GetInt64(0), r.GetInt64(1));
    }

    /// <summary>Every drive ever recorded, attached or not. <see cref="DiskInfo.IsAttached"/> tells them apart.</summary>
    public List<DiskInfo> GetDisks()
    {
        using var conn = Open();
        return ReadDisks(conn, null, "ORDER BY disk_id");
    }

    private static List<DiskInfo> ReadDisks(SqliteConnection conn, SqliteTransaction? tx, string clauses)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = $"SELECT disk_id, instance_name, friendly_name, volumes, media_type, size_bytes, serial, wear_percent, life_write_bytes, life_read_bytes, unique_id, device_number FROM disks {clauses};";
        var list = new List<DiskInfo>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new DiskInfo
            {
                DiskId = r.GetString(0),
                InstanceName = r.IsDBNull(1) ? "" : r.GetString(1),
                FriendlyName = r.IsDBNull(2) ? "" : r.GetString(2),
                Volumes = r.IsDBNull(3) ? "" : r.GetString(3),
                MediaType = (DiskMediaType)(r.IsDBNull(4) ? 0 : r.GetInt32(4)),
                SizeBytes = r.IsDBNull(5) ? 0 : r.GetInt64(5),
                SerialNumber = r.IsDBNull(6) ? "" : r.GetString(6),
                WearPercent = r.IsDBNull(7) ? null : r.GetInt32(7),
                LifetimeBytesWritten = r.IsDBNull(8) ? null : r.GetInt64(8),
                LifetimeBytesRead = r.IsDBNull(9) ? null : r.GetInt64(9),
                UniqueId = r.IsDBNull(10) ? "" : r.GetString(10),
                DeviceNumber = r.IsDBNull(11) ? null : r.GetInt32(11),
            });
        }
        return list;
    }

    // ---------------------------------------------------------------- Samples

    private const string ProcessAttributionKey = "process_attribution";
    private const string ProcessAttributionInterruptionKey = "process_attribution_interruption";

    /// <summary>
    /// Records how the collector attributes I/O to processes from <paramref name="sinceUtc"/> on,
    /// and the interruption that led to it, or none (which clears an earlier one).
    /// </summary>
    public void SetProcessAttribution(string mode, DateTime sinceUtc, string? interruption = null)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        using (var set = conn.CreateCommand())
        {
            set.Transaction = tx;
            set.CommandText = """
                INSERT INTO collector_state(key, value, updated_utc) VALUES($key, $value, $ts)
                ON CONFLICT(key) DO UPDATE SET value = excluded.value, updated_utc = excluded.updated_utc;
                """;
            set.Parameters.AddWithValue("$key", ProcessAttributionKey);
            set.Parameters.AddWithValue("$value", mode);
            set.Parameters.AddWithValue("$ts", ToUnix(sinceUtc));
            set.ExecuteNonQuery();
            set.Parameters["$key"].Value = ProcessAttributionInterruptionKey;
            if (interruption is not null)
            {
                set.Parameters["$value"].Value = interruption;
                set.ExecuteNonQuery();
            }
            else
            {
                set.CommandText = "DELETE FROM collector_state WHERE key = $key;";
                set.ExecuteNonQuery();
            }
        }
        tx.Commit();
    }

    /// <summary>The attribution mode the collector last recorded, or null if it never has.</summary>
    public ProcessAttributionStatus? GetProcessAttribution()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT key, value, updated_utc FROM collector_state WHERE key IN ($mode, $interruption);";
        cmd.Parameters.AddWithValue("$mode", ProcessAttributionKey);
        cmd.Parameters.AddWithValue("$interruption", ProcessAttributionInterruptionKey);
        (string Value, DateTime Utc)? mode = null, interruption = null;
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var entry = (r.GetString(1), FromUnix(r.GetInt64(2)));
            if (r.GetString(0) == ProcessAttributionKey) mode = entry;
            else interruption = entry;
        }
        return mode is null
            ? null
            : new ProcessAttributionStatus(mode.Value.Value, mode.Value.Utc, interruption?.Value);
    }

    public void AddCollectorHeartbeat(DateTime minuteUtc)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT OR IGNORE INTO collector_minute(ts_min) VALUES($ts);";
        cmd.Parameters.AddWithValue("$ts", ToUnix(minuteUtc));
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// Records that the given attached disks went unmeasured for at least part of
    /// <paramref name="minuteUtc"/>: their counters could not be read or were not bound.
    /// </summary>
    public void AddDiskGapMinutes(DateTime minuteUtc, IReadOnlyCollection<string> diskIds)
    {
        if (diskIds.Count == 0) return;
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT OR IGNORE INTO disk_gap_minute(disk_id, ts_min) VALUES($id, $ts);";
        var id = cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.AddWithValue("$ts", ToUnix(minuteUtc));
        foreach (string diskId in diskIds.Distinct(StringComparer.Ordinal))
        {
            id.Value = diskId;
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    /// <summary>
    /// The disks the collector expected to read in the latest minute it recorded: each one left a
    /// <c>disk_minute</c> row (it was read) or a <c>disk_gap_minute</c> row (it was not) for that minute.
    /// </summary>
    public HashSet<string> GetDisksExpectedInLatestMinute()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            WITH latest AS (SELECT MAX(ts_min) AS ts FROM collector_minute)
            SELECT disk_id FROM disk_minute WHERE ts_min = (SELECT ts FROM latest)
            UNION
            SELECT disk_id FROM disk_gap_minute WHERE ts_min = (SELECT ts FROM latest);
            """;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        using var r = cmd.ExecuteReader();
        while (r.Read())
            ids.Add(r.GetString(0));
        return ids;
    }

    /// <summary>
    /// Completed minutes in [fromUtc, toUtc) when the collector was monitoring. With
    /// <paramref name="diskIds"/>, a minute counts only if none of those disks went unmeasured in it,
    /// so a failed counter read is missing data rather than an idle minute.
    /// </summary>
    public MonitoringCoverage GetMonitoringCoverage(
        DateTime fromUtc,
        DateTime toUtc,
        IReadOnlyCollection<string>? diskIds = null)
    {
        int requestedMinutes = Math.Max(0, (int)Math.Ceiling((toUtc - fromUtc).TotalMinutes));
        if (requestedMinutes == 0)
            return default;

        using var conn = Open();
        using var cmd = conn.CreateCommand();
        string gapFilter = DiskGapFilter(cmd, diskIds, "monitored.ts_min");
        cmd.CommandText = $"""
            SELECT COUNT(*) FROM (
                SELECT ts_min FROM collector_minute
                WHERE ts_min >= $from AND ts_min < $to
                UNION
                SELECT ts_min FROM disk_minute
                WHERE ts_min >= $from AND ts_min < $to
            ) AS monitored
            WHERE 1 {gapFilter};
            """;
        cmd.Parameters.AddWithValue("$from", ToUnix(fromUtc));
        cmd.Parameters.AddWithValue("$to", ToUnix(toUtc));
        int monitoredMinutes = Convert.ToInt32(cmd.ExecuteScalar());
        return new MonitoringCoverage(Math.Min(monitoredMinutes, requestedMinutes), requestedMinutes);
    }

    /// <summary>
    /// Adds one parameter per distinct disk id and returns an <c>AND NOT EXISTS</c> clause that drops
    /// rows whose <paramref name="minuteColumn"/> is a gap minute for any of them; empty without disks.
    /// </summary>
    private static string DiskGapFilter(SqliteCommand cmd, IReadOnlyCollection<string>? diskIds, string minuteColumn)
    {
        if (diskIds is null || diskIds.Count == 0)
            return "";
        var names = new List<string>();
        foreach (string diskId in diskIds.Distinct(StringComparer.Ordinal))
        {
            string name = $"$gap{names.Count}";
            names.Add(name);
            cmd.Parameters.AddWithValue(name, diskId);
        }
        return $"""
            AND NOT EXISTS (
                SELECT 1 FROM disk_gap_minute AS gap
                WHERE gap.disk_id IN ({string.Join(", ", names)}) AND gap.ts_min = {minuteColumn})
            """;
    }

    public void AddDiskSamples(IReadOnlyCollection<DiskSample> samples)
    {
        if (samples.Count == 0) return;
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO disk_minute(ts_min, disk_id, read_bytes, write_bytes)
            VALUES($ts, $id, $r, $w)
            ON CONFLICT(ts_min, disk_id) DO UPDATE SET
                read_bytes  = read_bytes  + excluded.read_bytes,
                write_bytes = write_bytes + excluded.write_bytes;
            """;
        var pTs = cmd.CreateParameter(); pTs.ParameterName = "$ts"; cmd.Parameters.Add(pTs);
        var pId = cmd.CreateParameter(); pId.ParameterName = "$id"; cmd.Parameters.Add(pId);
        var pR = cmd.CreateParameter(); pR.ParameterName = "$r"; cmd.Parameters.Add(pR);
        var pW = cmd.CreateParameter(); pW.ParameterName = "$w"; cmd.Parameters.Add(pW);
        foreach (var s in samples)
        {
            pTs.Value = ToUnix(s.TimestampUtc);
            pId.Value = s.DiskId;
            pR.Value = s.ReadBytes;
            pW.Value = s.WriteBytes;
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    /// <summary>Adds granular disk points and removes points older than the live graph window.</summary>
    public void AddLiveDiskSamples(IReadOnlyCollection<LiveDiskSample> samples, DateTime cutoffUtc)
    {
        if (samples.Count == 0) return;
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                INSERT INTO disk_live(ts_utc_ms, disk_id, elapsed_ms, read_bytes, write_bytes)
                VALUES($ts, $id, $elapsed, $read, $write)
                ON CONFLICT(ts_utc_ms, disk_id) DO UPDATE SET
                    elapsed_ms = excluded.elapsed_ms,
                    read_bytes = excluded.read_bytes,
                    write_bytes = excluded.write_bytes;
                """;
            var timestamp = cmd.CreateParameter(); timestamp.ParameterName = "$ts"; cmd.Parameters.Add(timestamp);
            var diskId = cmd.CreateParameter(); diskId.ParameterName = "$id"; cmd.Parameters.Add(diskId);
            var elapsed = cmd.CreateParameter(); elapsed.ParameterName = "$elapsed"; cmd.Parameters.Add(elapsed);
            var read = cmd.CreateParameter(); read.ParameterName = "$read"; cmd.Parameters.Add(read);
            var write = cmd.CreateParameter(); write.ParameterName = "$write"; cmd.Parameters.Add(write);
            foreach (LiveDiskSample sample in samples)
            {
                timestamp.Value = new DateTimeOffset(DateTime.SpecifyKind(sample.TimestampUtc, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
                diskId.Value = sample.DiskId;
                elapsed.Value = sample.ElapsedMilliseconds;
                read.Value = sample.ReadBytes;
                write.Value = sample.WriteBytes;
                cmd.ExecuteNonQuery();
            }
        }

        using (var prune = conn.CreateCommand())
        {
            prune.CommandText = "DELETE FROM disk_live WHERE ts_utc_ms < $cutoff;";
            prune.Parameters.AddWithValue("$cutoff", new DateTimeOffset(DateTime.SpecifyKind(cutoffUtc, DateTimeKind.Utc)).ToUnixTimeMilliseconds());
            prune.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public void AddProcessSamples(IReadOnlyCollection<ProcessIoSample> samples)
    {
        if (samples.Count == 0) return;
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO proc_minute(ts_min, name, read_bytes, write_bytes)
            VALUES($ts, $name, $r, $w)
            ON CONFLICT(ts_min, name) DO UPDATE SET
                read_bytes  = read_bytes  + excluded.read_bytes,
                write_bytes = write_bytes + excluded.write_bytes;
            """;
        var pTs = cmd.CreateParameter(); pTs.ParameterName = "$ts"; cmd.Parameters.Add(pTs);
        var pName = cmd.CreateParameter(); pName.ParameterName = "$name"; cmd.Parameters.Add(pName);
        var pR = cmd.CreateParameter(); pR.ParameterName = "$r"; cmd.Parameters.Add(pR);
        var pW = cmd.CreateParameter(); pW.ParameterName = "$w"; cmd.Parameters.Add(pW);
        foreach (var s in samples)
        {
            pTs.Value = ToUnix(s.TimestampUtc);
            pName.Value = s.ProcessName;
            pR.Value = s.ReadBytes;
            pW.Value = s.WriteBytes;
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public void AddProcessFileSamples(IReadOnlyCollection<ProcessFileIoSample> samples)
    {
        if (samples.Count == 0) return;
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO proc_file_minute(ts_min, name, path, kind, read_bytes, write_bytes)
            VALUES($ts, $name, $path, $kind, $r, $w)
            ON CONFLICT(ts_min, name, path) DO UPDATE SET
                read_bytes  = read_bytes  + excluded.read_bytes,
                write_bytes = write_bytes + excluded.write_bytes;
            """;
        var pTs = cmd.CreateParameter(); pTs.ParameterName = "$ts"; cmd.Parameters.Add(pTs);
        var pName = cmd.CreateParameter(); pName.ParameterName = "$name"; cmd.Parameters.Add(pName);
        var pPath = cmd.CreateParameter(); pPath.ParameterName = "$path"; cmd.Parameters.Add(pPath);
        var pKind = cmd.CreateParameter(); pKind.ParameterName = "$kind"; cmd.Parameters.Add(pKind);
        var pR = cmd.CreateParameter(); pR.ParameterName = "$r"; cmd.Parameters.Add(pR);
        var pW = cmd.CreateParameter(); pW.ParameterName = "$w"; cmd.Parameters.Add(pW);
        foreach (var s in samples)
        {
            pTs.Value = ToUnix(s.TimestampUtc);
            pName.Value = s.ProcessName;
            pPath.Value = s.Path;
            pKind.Value = (int)s.Kind;
            pR.Value = s.ReadBytes;
            pW.Value = s.WriteBytes;
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    /// <summary>Files one process wrote to most during a window, ranked by write bytes.</summary>
    public List<FileTargetRank> GetTopFileTargets(string processName, DateTime fromUtc, DateTime toUtc, int topN)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT path, MAX(kind), SUM(write_bytes) AS w, SUM(read_bytes) AS r
            FROM proc_file_minute
            WHERE name = $n AND ts_min >= $from AND ts_min < $to
            GROUP BY path COLLATE NOCASE
            ORDER BY w DESC
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$n", processName);
        cmd.Parameters.AddWithValue("$from", ToUnix(fromUtc));
        cmd.Parameters.AddWithValue("$to", ToUnix(toUtc));
        cmd.Parameters.AddWithValue("$limit", topN);
        var list = new List<FileTargetRank>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new FileTargetRank
            {
                Path = r.GetString(0),
                Kind = (FileTargetKind)r.GetInt32(1),
                WriteBytes = r.GetInt64(2),
                ReadBytes = r.GetInt64(3),
            });
        }
        return list;
    }

    /// <summary>Total per-file write bytes recorded for a process in a window (the drill-down denominator).</summary>
    public long GetFileTargetWriteTotal(string processName, DateTime fromUtc, DateTime toUtc)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COALESCE(SUM(write_bytes), 0) FROM proc_file_minute WHERE name = $n AND ts_min >= $from AND ts_min < $to;";
        cmd.Parameters.AddWithValue("$n", processName);
        cmd.Parameters.AddWithValue("$from", ToUnix(fromUtc));
        cmd.Parameters.AddWithValue("$to", ToUnix(toUtc));
        return Convert.ToInt64(cmd.ExecuteScalar() ?? 0L);
    }

    /// <summary>
    /// Process/file pairs ranked by tracked writes. A null volume set includes every path; an
    /// empty set includes none. Volume roots use drive-letter form such as <c>C:</c>.
    /// </summary>
    public List<ProcessFileTargetRank> GetTopFileTargets(
        DateTime fromUtc,
        DateTime toUtc,
        IReadOnlyCollection<string>? volumeRoots,
        int topN,
        int offset = 0)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        string volumeFilter = AddFileTargetVolumeFilter(cmd, volumeRoots);
        cmd.CommandText = $"""
            SELECT name, path, MAX(kind), SUM(write_bytes) AS w, SUM(read_bytes) AS r
            FROM proc_file_minute
            WHERE ts_min >= $from AND ts_min < $to{volumeFilter}
            GROUP BY name COLLATE NOCASE, path COLLATE NOCASE
            ORDER BY w DESC, name COLLATE NOCASE, path COLLATE NOCASE
            LIMIT $limit OFFSET $offset;
            """;
        cmd.Parameters.AddWithValue("$from", ToUnix(fromUtc));
        cmd.Parameters.AddWithValue("$to", ToUnix(toUtc));
        cmd.Parameters.AddWithValue("$limit", topN);
        cmd.Parameters.AddWithValue("$offset", Math.Max(0, offset));

        var list = new List<ProcessFileTargetRank>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new ProcessFileTargetRank
            {
                ProcessName = reader.GetString(0),
                Path = reader.GetString(1),
                Kind = (FileTargetKind)reader.GetInt32(2),
                WriteBytes = reader.GetInt64(3),
                ReadBytes = reader.GetInt64(4),
            });
        }
        return list;
    }

    /// <summary>Processes ranked by their tracked file writes on the requested volumes.</summary>
    public List<ProcessRank> GetFileTargetProcessRanks(
        DateTime fromUtc,
        DateTime toUtc,
        IReadOnlyCollection<string>? volumeRoots,
        int topN)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        string volumeFilter = AddFileTargetVolumeFilter(cmd, volumeRoots);
        cmd.CommandText = $"""
            SELECT name, SUM(write_bytes) AS w, SUM(read_bytes) AS r
            FROM proc_file_minute
            WHERE ts_min >= $from AND ts_min < $to{volumeFilter}
            GROUP BY name COLLATE NOCASE
            ORDER BY w DESC
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$from", ToUnix(fromUtc));
        cmd.Parameters.AddWithValue("$to", ToUnix(toUtc));
        cmd.Parameters.AddWithValue("$limit", topN);

        var list = new List<ProcessRank>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new ProcessRank
            {
                ProcessName = reader.GetString(0),
                WriteBytes = reader.GetInt64(1),
                ReadBytes = reader.GetInt64(2),
            });
        }
        return list;
    }

    /// <summary>Per-minute tracked file writes on the requested volumes.</summary>
    public List<(DateTime MinuteUtc, long WriteBytes)> GetFileTargetMinuteWrites(
        DateTime fromUtc,
        DateTime toUtc,
        IReadOnlyCollection<string>? volumeRoots)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        string volumeFilter = AddFileTargetVolumeFilter(cmd, volumeRoots);
        cmd.CommandText = $"""
            SELECT ts_min, SUM(write_bytes)
            FROM proc_file_minute
            WHERE ts_min >= $from AND ts_min < $to{volumeFilter}
            GROUP BY ts_min
            ORDER BY ts_min;
            """;
        cmd.Parameters.AddWithValue("$from", ToUnix(fromUtc));
        cmd.Parameters.AddWithValue("$to", ToUnix(toUtc));

        var list = new List<(DateTime, long)>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            list.Add((FromUnix(reader.GetInt64(0)), reader.GetInt64(1)));
        return list;
    }

    /// <summary>Total tracked file writes on the requested volumes.</summary>
    public long GetFileTargetWriteTotal(
        DateTime fromUtc,
        DateTime toUtc,
        IReadOnlyCollection<string>? volumeRoots)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        string volumeFilter = AddFileTargetVolumeFilter(cmd, volumeRoots);
        cmd.CommandText = $"""
            SELECT COALESCE(SUM(write_bytes), 0)
            FROM proc_file_minute
            WHERE ts_min >= $from AND ts_min < $to{volumeFilter};
            """;
        cmd.Parameters.AddWithValue("$from", ToUnix(fromUtc));
        cmd.Parameters.AddWithValue("$to", ToUnix(toUtc));
        return Convert.ToInt64(cmd.ExecuteScalar() ?? 0L);
    }

    private static string AddFileTargetVolumeFilter(
        SqliteCommand command,
        IReadOnlyCollection<string>? volumeRoots)
    {
        if (volumeRoots is null)
            return "";

        string[] roots = volumeRoots
            .Select(root => root.Trim().TrimEnd('\\'))
            .Where(root => root.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (roots.Length == 0)
            return " AND 0 = 1";

        var predicates = new string[roots.Length];
        for (int index = 0; index < roots.Length; index++)
        {
            string parameterName = $"$volume{index}";
            predicates[index] = $"path LIKE {parameterName} COLLATE NOCASE";
            command.Parameters.AddWithValue(parameterName, roots[index] + "\\%");
        }

        return $" AND ({string.Join(" OR ", predicates)})";
    }

    // ---------------------------------------------------------------- Trend queries
    /// <summary>
    /// Returns hour-aligned (UTC) read/write totals for one disk between two instants.
    /// Callers roll these into day/week buckets in local time.
    /// </summary>
    public List<(DateTime HourStartUtc, long Read, long Write)> GetHourlyDiskTotals(string diskId, DateTime fromUtc, DateTime toUtc)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT (ts_min / 3600) * 3600 AS hour, SUM(read_bytes), SUM(write_bytes)
            FROM disk_minute
            WHERE disk_id = $id AND ts_min >= $from AND ts_min < $to
            GROUP BY hour
            ORDER BY hour;
            """;
        cmd.Parameters.AddWithValue("$id", diskId);
        cmd.Parameters.AddWithValue("$from", ToUnix(fromUtc));
        cmd.Parameters.AddWithValue("$to", ToUnix(toUtc));
        var list = new List<(DateTime, long, long)>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            list.Add((FromUnix(r.GetInt64(0)), r.GetInt64(1), r.GetInt64(2)));
        return list;
    }

    /// <summary>
    /// Returns physical write totals in fixed buckets relative to <paramref name="fromUtc"/>.
    /// Each timestamp marks the end of its bucket, ready for cumulative trend plotting.
    /// </summary>
    public List<(DateTime BucketEndUtc, long WriteBytes)> GetDiskWriteBuckets(
        string diskId,
        DateTime fromUtc,
        DateTime toUtc,
        TimeSpan bucketSize)
    {
        long from = ToUnix(fromUtc);
        long to = ToUnix(toUtc);
        if (to <= from)
            return [];

        long bucketSeconds = Math.Max(60, (long)Math.Ceiling(bucketSize.TotalSeconds));
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT CAST((ts_min - $from) / $bucket AS INTEGER) AS bucket_index,
                   SUM(write_bytes)
            FROM disk_minute
            WHERE disk_id = $id AND ts_min >= $from AND ts_min < $to
            GROUP BY bucket_index
            ORDER BY bucket_index;
            """;
        cmd.Parameters.AddWithValue("$id", diskId);
        cmd.Parameters.AddWithValue("$from", from);
        cmd.Parameters.AddWithValue("$to", to);
        cmd.Parameters.AddWithValue("$bucket", bucketSeconds);

        var list = new List<(DateTime, long)>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            long bucketEnd = Math.Min(to, from + ((reader.GetInt64(0) + 1) * bucketSeconds));
            list.Add((FromUnix(bucketEnd), reader.GetInt64(1)));
        }
        return list;
    }

    public (long Read, long Write) GetDiskTotals(string diskId, DateTime fromUtc, DateTime toUtc)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT COALESCE(SUM(read_bytes),0), COALESCE(SUM(write_bytes),0)
            FROM disk_minute
            WHERE disk_id = $id AND ts_min >= $from AND ts_min < $to;
            """;
        cmd.Parameters.AddWithValue("$id", diskId);
        cmd.Parameters.AddWithValue("$from", ToUnix(fromUtc));
        cmd.Parameters.AddWithValue("$to", ToUnix(toUtc));
        using var r = cmd.ExecuteReader();
        r.Read();
        return (r.GetInt64(0), r.GetInt64(1));
    }

    /// <summary>
    /// Per-minute total I/O (read + write bytes) for a disk over a period. One entry per recorded
    /// minute; minutes with no activity are simply absent (callers treat them as zero).
    /// </summary>
    public List<long> GetDiskMinuteTotals(string diskId, DateTime fromUtc, DateTime toUtc)
        => GetDiskMinuteTotals([diskId], fromUtc, toUtc);

    /// <summary>
    /// Per-minute total I/O across selected disks. Activity from disks in the same minute is
    /// summed before the values are returned, so aggregate rate statistics represent the whole
    /// machine rather than treating each disk-minute as a separate minute. Minutes in which any
    /// selected disk went unmeasured are left out, as <see cref="GetMonitoringCoverage"/> leaves them out.
    /// </summary>
    public List<long> GetDiskMinuteTotals(
        IReadOnlyCollection<string> diskIds,
        DateTime fromUtc,
        DateTime toUtc)
    {
        if (diskIds.Count == 0)
            return [];

        using var conn = Open();
        using var cmd = conn.CreateCommand();
        var parameterNames = new List<string>(diskIds.Count);
        int index = 0;
        foreach (string diskId in diskIds.Distinct(StringComparer.Ordinal))
        {
            string parameterName = $"$id{index++}";
            parameterNames.Add(parameterName);
            cmd.Parameters.AddWithValue(parameterName, diskId);
        }
        string gapFilter = DiskGapFilter(cmd, diskIds, "disk_minute.ts_min");
        cmd.CommandText = $"""
            SELECT SUM(read_bytes + write_bytes)
            FROM disk_minute
            WHERE disk_id IN ({string.Join(", ", parameterNames)})
              AND ts_min >= $from AND ts_min < $to
              {gapFilter}
            GROUP BY ts_min
            ORDER BY ts_min;
            """;
        cmd.Parameters.AddWithValue("$from", ToUnix(fromUtc));
        cmd.Parameters.AddWithValue("$to", ToUnix(toUtc));
        var list = new List<long>();
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(r.GetInt64(0));
        return list;
    }

    /// <summary>Returns granular samples for the selected disk in chronological order.</summary>
    public List<LiveDiskSample> GetLiveDiskSamples(string diskId, DateTime fromUtc)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT ts_utc_ms, elapsed_ms, read_bytes, write_bytes
            FROM disk_live
            WHERE disk_id = $id AND ts_utc_ms >= $from
            ORDER BY ts_utc_ms;
            """;
        cmd.Parameters.AddWithValue("$id", diskId);
        cmd.Parameters.AddWithValue("$from", new DateTimeOffset(DateTime.SpecifyKind(fromUtc, DateTimeKind.Utc)).ToUnixTimeMilliseconds());
        var samples = new List<LiveDiskSample>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            samples.Add(new LiveDiskSample
            {
                TimestampUtc = DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(0)).UtcDateTime,
                DiskId = diskId,
                ElapsedMilliseconds = reader.GetInt32(1),
                ReadBytes = reader.GetInt64(2),
                WriteBytes = reader.GetInt64(3),
            });
        }
        return samples;
    }

    /// <summary>Earliest minute recorded for a disk (used to scope "since monitoring began").</summary>
    public DateTime? GetEarliestSample(string diskId)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT MIN(ts_min) FROM disk_minute WHERE disk_id = $id;";
        cmd.Parameters.AddWithValue("$id", diskId);
        var val = cmd.ExecuteScalar();
        if (val is null || val is DBNull) return null;
        return FromUnix(Convert.ToInt64(val));
    }

    private DateTime? GetEarliestGap(string diskId)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT MIN(ts_min) FROM disk_gap_minute WHERE disk_id = $id;";
        cmd.Parameters.AddWithValue("$id", diskId);
        var val = cmd.ExecuteScalar();
        if (val is null || val is DBNull) return null;
        return FromUnix(Convert.ToInt64(val));
    }

    /// <summary>
    /// The disk's recent physical write rate over the configured coverage window (or since it was first
    /// expected: its first reading or its first unmeasured minute, whichever came first), counting only
    /// minutes in which the disk itself was measured.
    /// </summary>
    public MonitoringRateStats GetRecentDiskWriteRate(
        string diskId,
        DateTime nowUtc,
        double highCoveragePercent,
        int coverageWindowDays = 7)
    {
        DateTime? earliest = GetEarliestSample(diskId);
        if (earliest is null)
            return default;
        // Minutes the disk went unmeasured before its first reading still count against its coverage.
        if (GetEarliestGap(diskId) is DateTime firstGap && firstGap < earliest.Value)
            earliest = firstGap;

        int windowDays = Math.Clamp(coverageWindowDays, 1, 365);
        DateTime fromUtc = nowUtc - earliest.Value >= TimeSpan.FromDays(windowDays)
            ? nowUtc.AddDays(-windowDays)
            : earliest.Value;
        return GetDiskWriteRate([diskId], fromUtc, nowUtc, highCoveragePercent);
    }

    /// <summary>
    /// The combined physical write rate of <paramref name="diskIds"/> over [fromUtc, toUtc). Coverage
    /// and bytes both use only minutes in which every listed disk was measured, so a failed or missing
    /// counter reading neither counts as idle time nor leaves a partial minute's bytes behind.
    /// </summary>
    public MonitoringRateStats GetDiskWriteRate(
        IReadOnlyCollection<string> diskIds,
        DateTime fromUtc,
        DateTime toUtc,
        double highCoveragePercent)
    {
        MonitoringCoverage coverage = GetMonitoringCoverage(fromUtc, toUtc, diskIds);
        long writeBytes = 0;
        if (diskIds.Count > 0 && coverage.RequestedMinutes > 0)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            var parameterNames = new List<string>();
            foreach (string diskId in diskIds.Distinct(StringComparer.Ordinal))
            {
                string parameterName = $"$id{parameterNames.Count}";
                parameterNames.Add(parameterName);
                cmd.Parameters.AddWithValue(parameterName, diskId);
            }
            string gapFilter = DiskGapFilter(cmd, diskIds, "disk_minute.ts_min");
            cmd.CommandText = $"""
                SELECT COALESCE(SUM(write_bytes), 0)
                FROM disk_minute
                WHERE disk_id IN ({string.Join(", ", parameterNames)})
                  AND ts_min >= $from AND ts_min < $to
                  {gapFilter};
                """;
            cmd.Parameters.AddWithValue("$from", ToUnix(fromUtc));
            cmd.Parameters.AddWithValue("$to", ToUnix(toUtc));
            writeBytes = Convert.ToInt64(cmd.ExecuteScalar());
        }
        return MonitoringRateStats.Compute(
            writeBytes,
            coverage.MonitoredMinutes,
            coverage.RequestedMinutes,
            highCoveragePercent);
    }

    /// <summary>
    /// The <paramref name="topN"/> heaviest writers within [fromUtc, toUtc), heaviest first. Names in
    /// <paramref name="excludedNames"/> are skipped before the limit applies, so an excluded process
    /// never takes a place that another process could fill.
    /// </summary>
    public List<ProcessRank> GetTopProcesses(
        DateTime fromUtc,
        DateTime toUtc,
        int topN,
        IReadOnlySet<string>? excludedNames = null)
    {
        bool filter = excludedNames is { Count: > 0 };
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT name, SUM(write_bytes) AS w, SUM(read_bytes) AS r
            FROM proc_minute
            WHERE ts_min >= $from AND ts_min < $to
            GROUP BY name
            ORDER BY w DESC
            LIMIT $n;
            """;
        cmd.Parameters.AddWithValue("$from", ToUnix(fromUtc));
        cmd.Parameters.AddWithValue("$to", ToUnix(toUtc));
        // Exclusions are applied while reading, not in SQL, so names compare with the caller's set
        // (process snoozes ignore case, and SQLite's NOCASE folds only ASCII). LIMIT -1 is no limit;
        // the loop stops as soon as topN rows are kept.
        cmd.Parameters.AddWithValue("$n", filter ? -1 : topN);
        var list = new List<ProcessRank>();
        using var r = cmd.ExecuteReader();
        // A negative topN means no limit, as SQLite's LIMIT treats it.
        while ((!filter || topN < 0 || list.Count < topN) && r.Read())
        {
            string name = r.GetString(0);
            if (filter && excludedNames!.Contains(name)) continue;
            list.Add(new ProcessRank { ProcessName = name, WriteBytes = r.GetInt64(1), ReadBytes = r.GetInt64(2) });
        }
        return list;
    }

    /// <summary>Total write bytes attributed to one process within [fromUtc, toUtc).</summary>
    public long GetProcessWrite(string name, DateTime fromUtc, DateTime toUtc)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COALESCE(SUM(write_bytes), 0) FROM proc_minute WHERE name = $n AND ts_min >= $from AND ts_min < $to;";
        cmd.Parameters.AddWithValue("$n", name);
        cmd.Parameters.AddWithValue("$from", ToUnix(fromUtc));
        cmd.Parameters.AddWithValue("$to", ToUnix(toUtc));
        return Convert.ToInt64(cmd.ExecuteScalar() ?? 0L);
    }

    /// <summary>
    /// Per-minute write bytes for one process, ordered oldest first, as (minute, bytes) pairs.
    /// Minutes with no recorded activity are absent; callers plotting a continuous series treat
    /// the gaps as zero.
    /// </summary>
    public List<(DateTime MinuteUtc, long WriteBytes)> GetProcessMinuteWrites(string name, DateTime fromUtc, DateTime toUtc)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT ts_min, SUM(write_bytes)
            FROM proc_minute
            WHERE name = $n AND ts_min >= $from AND ts_min < $to
            GROUP BY ts_min
            ORDER BY ts_min;
            """;
        cmd.Parameters.AddWithValue("$n", name);
        cmd.Parameters.AddWithValue("$from", ToUnix(fromUtc));
        cmd.Parameters.AddWithValue("$to", ToUnix(toUtc));

        var list = new List<(DateTime, long)>();
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add((FromUnix(r.GetInt64(0)), r.GetInt64(1)));
        return list;
    }

    /// <summary>Total write bytes across ALL processes within [fromUtc, toUtc).</summary>
    public long GetAllProcessesWrite(DateTime fromUtc, DateTime toUtc)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COALESCE(SUM(write_bytes), 0) FROM proc_minute WHERE ts_min >= $from AND ts_min < $to;";
        cmd.Parameters.AddWithValue("$from", ToUnix(fromUtc));
        cmd.Parameters.AddWithValue("$to", ToUnix(toUtc));
        return Convert.ToInt64(cmd.ExecuteScalar() ?? 0L);
    }

    // ---------------------------------------------------------------- Alerts

    public long InsertAlert(AlertRecord alert)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO alerts(ts_utc, severity, rule_key, title, message, value, threshold, acknowledged)
            VALUES($ts, $sev, $rule, $title, $msg, $val, $thr, 0);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$ts", ToUnix(alert.TimestampUtc));
        cmd.Parameters.AddWithValue("$sev", (int)alert.Severity);
        cmd.Parameters.AddWithValue("$rule", alert.RuleKey);
        cmd.Parameters.AddWithValue("$title", alert.Title);
        cmd.Parameters.AddWithValue("$msg", alert.Message);
        cmd.Parameters.AddWithValue("$val", alert.Value);
        cmd.Parameters.AddWithValue("$thr", alert.Threshold);
        return (long)(cmd.ExecuteScalar() ?? 0L);
    }

    public DateTime? GetLastAlertTime(string ruleKey)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT MAX(ts_utc) FROM alerts WHERE rule_key = $rule;";
        cmd.Parameters.AddWithValue("$rule", ruleKey);
        var val = cmd.ExecuteScalar();
        if (val is null || val is DBNull) return null;
        return FromUnix(Convert.ToInt64(val));
    }

    public List<AlertRecord> GetRecentAlerts(int limit, bool unacknowledgedOnly = false, DateTime? sinceUtc = null)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        var clauses = new List<string>();
        if (unacknowledgedOnly) clauses.Add("acknowledged = 0");
        if (sinceUtc is not null) clauses.Add("ts_utc >= $since");
        var where = clauses.Count > 0 ? "WHERE " + string.Join(" AND ", clauses) : "";
        cmd.CommandText = $"""
            SELECT id, ts_utc, severity, rule_key, title, message, value, threshold, acknowledged
            FROM alerts
            {where}
            ORDER BY ts_utc DESC
            LIMIT $n;
            """;
        cmd.Parameters.AddWithValue("$n", limit);
        if (sinceUtc is not null) cmd.Parameters.AddWithValue("$since", ToUnix(sinceUtc.Value));
        var list = new List<AlertRecord>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new AlertRecord
            {
                Id = r.GetInt64(0),
                TimestampUtc = FromUnix(r.GetInt64(1)),
                Severity = (AlertSeverity)r.GetInt32(2),
                RuleKey = r.GetString(3),
                Title = r.GetString(4),
                Message = r.GetString(5),
                Value = r.GetDouble(6),
                Threshold = r.GetDouble(7),
                Acknowledged = r.GetInt32(8) != 0,
            });
        }
        return list;
    }

    public void AcknowledgeAlerts(IEnumerable<long>? ids = null)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        if (ids is null)
        {
            cmd.CommandText = "UPDATE alerts SET acknowledged = 1 WHERE acknowledged = 0;";
            cmd.ExecuteNonQuery();
            return;
        }
        cmd.CommandText = "UPDATE alerts SET acknowledged = 1 WHERE id = $id;";
        var p = cmd.CreateParameter(); p.ParameterName = "$id"; cmd.Parameters.Add(p);
        using var tx = conn.BeginTransaction();
        cmd.Transaction = tx;
        foreach (var id in ids) { p.Value = id; cmd.ExecuteNonQuery(); }
        tx.Commit();
    }

    /// <summary>Permanently hides the selected alert records from the main Alert center.</summary>
    public void DismissAlerts(IEnumerable<long> ids) => AcknowledgeAlerts(ids);

    /// <summary>Restores dismissed alert records so they can appear in the main Alert center again.</summary>
    public void RestoreAlerts(IEnumerable<long> ids)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE alerts SET acknowledged = 0 WHERE id = $id;";
        var p = cmd.CreateParameter(); p.ParameterName = "$id"; cmd.Parameters.Add(p);
        using var tx = conn.BeginTransaction();
        cmd.Transaction = tx;
        foreach (var id in ids) { p.Value = id; cmd.ExecuteNonQuery(); }
        tx.Commit();
    }

    /// <summary>Acknowledges all outstanding alerts raised for a specific process (rule proc-1h).</summary>
    public void AcknowledgeProcessAlerts(string processName)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE alerts SET acknowledged = 1 WHERE acknowledged = 0 AND rule_key = $rule;";
        cmd.Parameters.AddWithValue("$rule", $"proc-1h:{processName}");
        cmd.ExecuteNonQuery();
    }

    /// <summary>Acknowledges all outstanding alerts sharing a rule key (e.g. all repeats of one condition).</summary>
    public void AcknowledgeAlertsByRule(string ruleKey)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE alerts SET acknowledged = 1 WHERE acknowledged = 0 AND rule_key = $rule;";
        cmd.Parameters.AddWithValue("$rule", ruleKey);
        cmd.ExecuteNonQuery();
    }

    // ---------------------------------------------------------------- Snoozes

    /// <summary>Suppresses per-process alerts for <paramref name="name"/> until <paramref name="untilUtc"/>.</summary>
    public void SnoozeProcess(string name, DateTime untilUtc)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO process_snoozes(name, until_utc) VALUES($n, $u)
            ON CONFLICT(name) DO UPDATE SET until_utc = excluded.until_utc;
            """;
        cmd.Parameters.AddWithValue("$n", name);
        cmd.Parameters.AddWithValue("$u", ToUnix(untilUtc));
        cmd.ExecuteNonQuery();
    }

    /// <summary>Removes any snooze for a process (re-enables its alerts immediately).</summary>
    public void ClearProcessSnooze(string name)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM process_snoozes WHERE name = $n;";
        cmd.Parameters.AddWithValue("$n", name);
        cmd.ExecuteNonQuery();
    }

    /// <summary>Returns the set of process names whose snooze is still active at <paramref name="nowUtc"/>.</summary>
    public HashSet<string> GetActiveProcessSnoozes(DateTime nowUtc)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT name FROM process_snoozes WHERE until_utc > $now;";
        cmd.Parameters.AddWithValue("$now", ToUnix(nowUtc));
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var r = cmd.ExecuteReader();
        while (r.Read()) set.Add(r.GetString(0));
        return set;
    }

    /// <summary>Active per-process snoozes with their expiry, for display.</summary>
    public List<(string Name, DateTime UntilUtc)> GetProcessSnoozes(DateTime nowUtc)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT name, until_utc FROM process_snoozes WHERE until_utc > $now ORDER BY until_utc DESC;";
        cmd.Parameters.AddWithValue("$now", ToUnix(nowUtc));
        var list = new List<(string, DateTime)>();
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add((r.GetString(0), FromUnix(r.GetInt64(1))));
        return list;
    }

    /// <summary>Suppresses ALL alerts (every process and disk) until <paramref name="untilUtc"/>.</summary>
    public void SnoozeAllAlerts(DateTime untilUtc)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO global_snooze(id, until_utc) VALUES(1, $u)
            ON CONFLICT(id) DO UPDATE SET until_utc = excluded.until_utc;
            """;
        cmd.Parameters.AddWithValue("$u", ToUnix(untilUtc));
        cmd.ExecuteNonQuery();
    }

    /// <summary>Removes the global snooze (re-enables all alerts immediately).</summary>
    public void ClearGlobalSnooze()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM global_snooze WHERE id = 1;";
        cmd.ExecuteNonQuery();
    }

    /// <summary>True when a global "snooze all alerts" is still in effect at <paramref name="nowUtc"/>.</summary>
    public bool IsGlobalSnoozeActive(DateTime nowUtc)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM global_snooze WHERE id = 1 AND until_utc > $now;";
        cmd.Parameters.AddWithValue("$now", ToUnix(nowUtc));
        return cmd.ExecuteScalar() is not null;
    }

    /// <summary>The global snooze expiry if one is active at <paramref name="nowUtc"/>, else null.</summary>
    public DateTime? GetGlobalSnoozeUntil(DateTime nowUtc)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT until_utc FROM global_snooze WHERE id = 1 AND until_utc > $now;";
        cmd.Parameters.AddWithValue("$now", ToUnix(nowUtc));
        var val = cmd.ExecuteScalar();
        return val is null or DBNull ? null : FromUnix(Convert.ToInt64(val));
    }

    /// <summary>Suppresses one alert rule, such as one disk's endurance warning.</summary>
    public void SnoozeAlertRule(string ruleKey, DateTime untilUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ruleKey);
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO alert_snoozes(rule_key, until_utc) VALUES($rule, $until)
            ON CONFLICT(rule_key) DO UPDATE SET until_utc = excluded.until_utc;
            """;
        cmd.Parameters.AddWithValue("$rule", ruleKey);
        cmd.Parameters.AddWithValue("$until", ToUnix(untilUtc));
        cmd.ExecuteNonQuery();
    }

    public bool IsAlertRuleSnoozed(string ruleKey, DateTime nowUtc)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM alert_snoozes WHERE rule_key = $rule AND until_utc > $now;";
        cmd.Parameters.AddWithValue("$rule", ruleKey);
        cmd.Parameters.AddWithValue("$now", ToUnix(nowUtc));
        return cmd.ExecuteScalar() is not null;
    }

    public DateTime? GetAlertRuleSnoozeUntil(string ruleKey, DateTime nowUtc)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT until_utc FROM alert_snoozes WHERE rule_key = $rule AND until_utc > $now;";
        cmd.Parameters.AddWithValue("$rule", ruleKey);
        cmd.Parameters.AddWithValue("$now", ToUnix(nowUtc));
        object? value = cmd.ExecuteScalar();
        return value is null or DBNull ? null : FromUnix(Convert.ToInt64(value));
    }

    // ---------------------------------------------------------------- Auto-suspend

    /// <summary>Distinct process names ever recorded, for populating the auto-suspend picker.</summary>
    public List<string> GetKnownProcessNames()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT DISTINCT name FROM proc_minute ORDER BY name COLLATE NOCASE;";
        var list = new List<string>();
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(r.GetString(0));
        return list;
    }

    /// <summary>
    /// Records the exact processes currently suspended by the app, replacing whatever was recorded
    /// for <paramref name="name"/> (matched case-insensitively).
    /// </summary>
    public void AddSuspendedProcess(
        string name,
        DateTime suspendedUtc,
        string? executablePath = null,
        IReadOnlyList<ProcessControl.ProcessIdentity>? processIdentities = null,
        DateTime? resumeAtUtc = null,
        SuspendSource source = SuspendSource.Manual)
        => UpdateSuspendedProcess(name, _ => new SuspendedProcessState(
            name, suspendedUtc, executablePath, processIdentities ?? [], resumeAtUtc, source));

    /// <summary>Clears the suspended record for a process (call after resuming it).</summary>
    public void RemoveSuspendedProcess(string name) => UpdateSuspendedProcess(name, _ => null);

    /// <summary>
    /// Atomically rewrites the suspension record for <paramref name="name"/>. Every row matching it
    /// case-insensitively (older versions could store case variants) is read and merged, passed to
    /// <paramref name="update"/>, and replaced by the result in one write transaction; null deletes
    /// the record. Trays in other Windows sessions and notification processes write this table too,
    /// so a read-modify-write must not interleave with theirs.
    /// </summary>
    public SuspendedProcessState? UpdateSuspendedProcess(
        string name,
        Func<SuspendedProcessState?, SuspendedProcessState?> update)
    {
        ArgumentNullException.ThrowIfNull(update);
        using var conn = Open();
        using var tx = conn.BeginTransaction(deferred: false);
        var rows = ReadSuspendedRows(conn, tx)
            .Where(row => string.Equals(row.Name, name, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var next = update(SuspendedProcessState.Merge(rows));
        if (next is not null && !string.Equals(next.Name, name, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"A suspension record for '{name}' cannot be renamed to '{next.Name}'.", nameof(update));

        foreach (var row in rows)
        {
            using var delete = conn.CreateCommand();
            delete.Transaction = tx;
            delete.CommandText = "DELETE FROM suspended_processes WHERE name = $n;";
            delete.Parameters.AddWithValue("$n", row.Name);
            delete.ExecuteNonQuery();
        }

        if (next is not null)
        {
            using var insert = conn.CreateCommand();
            insert.Transaction = tx;
            insert.CommandText = """
                INSERT INTO suspended_processes(
                    name, suspended_utc, executable_path, process_identities, resume_at_utc, source)
                VALUES($n, $u, $p, $i, $r, $s);
                """;
            insert.Parameters.AddWithValue("$n", next.Name);
            insert.Parameters.AddWithValue("$u", ToUnix(next.SuspendedUtc));
            insert.Parameters.AddWithValue("$p", (object?)next.ExecutablePath ?? DBNull.Value);
            insert.Parameters.AddWithValue(
                "$i",
                next.ProcessIdentities is { Count: > 0 }
                    ? JsonSerializer.Serialize(next.ProcessIdentities)
                    : DBNull.Value);
            insert.Parameters.AddWithValue("$r", next.ResumeAtUtc is DateTime due ? ToUnix(due) : DBNull.Value);
            insert.Parameters.AddWithValue("$s", (int)next.Source);
            insert.ExecuteNonQuery();
        }

        tx.Commit();
        return next;
    }

    /// <summary>Processes the app currently considers suspended, with the time each was suspended.</summary>
    public List<(string Name, DateTime SuspendedUtc)> GetSuspendedProcesses()
        => GetSuspendedProcessStates()
            .Select(state => (state.Name, state.SuspendedUtc))
            .ToList();

    /// <summary>One merged state per process name (case-insensitive), most recently suspended first.</summary>
    public List<SuspendedProcessState> GetSuspendedProcessStates()
    {
        using var conn = Open();
        return ReadSuspendedRows(conn, null)
            .GroupBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group => SuspendedProcessState.Merge(group.ToList())!)
            .OrderByDescending(state => state.SuspendedUtc)
            .ToList();
    }

    public SuspendedProcessState? GetSuspendedProcessState(string name)
        => GetSuspendedProcessStates()
            .FirstOrDefault(state => string.Equals(state.Name, name, StringComparison.OrdinalIgnoreCase));

    private static List<SuspendedProcessState> ReadSuspendedRows(SqliteConnection conn, SqliteTransaction? tx)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            SELECT name, suspended_utc, executable_path, process_identities, resume_at_utc, source
            FROM suspended_processes
            ORDER BY suspended_utc DESC;
            """;
        var list = new List<SuspendedProcessState>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new SuspendedProcessState(
                r.GetString(0),
                FromUnix(r.GetInt64(1)),
                r.IsDBNull(2) ? null : r.GetString(2),
                DeserializeProcessIdentities(r.IsDBNull(3) ? null : r.GetString(3)),
                r.IsDBNull(4) ? null : FromUnix(r.GetInt64(4)),
                r.IsDBNull(5) ? SuspendSource.Manual : (SuspendSource)r.GetInt32(5)));
        }
        return list;
    }

    private static IReadOnlyList<ProcessControl.ProcessIdentity> DeserializeProcessIdentities(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > 64 * 1024)
            return [];
        try
        {
            return JsonSerializer.Deserialize<List<ProcessControl.ProcessIdentity>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>Set of process names the app currently considers suspended (case-insensitive).</summary>
    public HashSet<string> GetSuspendedProcessNames()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT name FROM suspended_processes;";
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var r = cmd.ExecuteReader();
        while (r.Read()) set.Add(r.GetString(0));
        return set;
    }

    // ---------------------------------------------------------------- Maintenance

    /// <summary>
    /// Forces a write-ahead-log checkpoint, folding the WAL back into the main database file
    /// and truncating it. Because the repository pools connections, the WAL is never truncated
    /// by the usual "last connection closed" path, so this should be called periodically to keep
    /// the -wal file from growing. Best-effort: a concurrent reader/writer can make the
    /// checkpoint partial, in which case it simply runs again next time.
    /// </summary>
    public void Checkpoint()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
        cmd.ExecuteNonQuery();
    }

    public int PruneOlderThan(DateTime cutoffUtc)
    {
        using var conn = Open();
        var cutoff = ToUnix(cutoffUtc);
        int removed = 0;
        foreach (var (table, col) in new[] { ("disk_minute", "ts_min"), ("proc_minute", "ts_min"), ("collector_minute", "ts_min"), ("disk_gap_minute", "ts_min"), ("alerts", "ts_utc") })
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"DELETE FROM {table} WHERE {col} < $cutoff;";
            cmd.Parameters.AddWithValue("$cutoff", cutoff);
            removed += cmd.ExecuteNonQuery();
        }
        return removed;
    }

    /// <summary>
    /// Prunes per-file rows separately: they are far more numerous than the per-process rollup,
    /// so they keep a shorter history.
    /// </summary>
    public int PruneFileTargetsOlderThan(DateTime cutoffUtc)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM proc_file_minute WHERE ts_min < $cutoff;";
        cmd.Parameters.AddWithValue("$cutoff", ToUnix(cutoffUtc));
        return cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// Rebuilds the database file, returning pages freed by pruning to the file system.
    /// </summary>
    /// <remarks>
    /// Deleting rows only marks pages reusable, so a database that has pruned a lot of history
    /// stays large on disk until it is rebuilt. The WAL is folded back into the main file first
    /// because VACUUM cannot reclaim space that is still only recorded in the log.
    /// </remarks>
    public void Vacuum()
    {
        using var conn = Open();

        using (var before = conn.CreateCommand())
        {
            before.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
            before.ExecuteNonQuery();
        }

        using (var vacuum = conn.CreateCommand())
        {
            vacuum.CommandText = "VACUUM;";
            // A rebuild rewrites the whole file, so it can far exceed the default command timeout.
            vacuum.CommandTimeout = 0;
            vacuum.ExecuteNonQuery();
        }

        // VACUUM writes the rebuilt pages through the log, so without a second checkpoint the
        // reclaimed space stays parked in the -wal file and the database appears to have grown.
        using var after = conn.CreateCommand();
        after.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
        after.ExecuteNonQuery();
    }
}
