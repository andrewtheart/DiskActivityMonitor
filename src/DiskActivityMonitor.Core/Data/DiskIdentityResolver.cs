using System.Globalization;
using DiskActivityMonitor.Core.Models;

namespace DiskActivityMonitor.Core.Data;

/// <summary>
/// A drive identity resolution can bind to: a database row, or (with no <see cref="DeviceNumber"/>
/// and no history) an id that per-drive settings reserve for a drive the database does not hold.
/// </summary>
internal sealed record KnownDisk(
    string DiskId,
    string? UniqueId,
    int? DeviceNumber,
    string Serial,
    long SizeBytes,
    long LastSeenUnix,
    string FriendlyName = "",
    string InstanceName = "");

/// <summary>
/// Where a detected drive's data is recorded. A null <paramref name="DiskId"/> means the scan could
/// not resolve the drive, so nothing about it is recorded or sampled until a later scan identifies
/// it. <paramref name="IdentityConfirmed"/> means the drive reported a unique id that belongs to it
/// alone, so the row can store it.
/// </summary>
internal readonly record struct DiskAssignment(DiskInfo Detected, string? DiskId, bool IsNew, bool IdentityConfirmed);

/// <summary>
/// The assignments for one scan, and the unique ids found to belong to more than one drive (a bridge
/// or enclosure id), which no row may keep.
/// </summary>
internal sealed record DiskResolution(IReadOnlyList<DiskAssignment> Assignments, IReadOnlyCollection<string> SharedUniqueIds);

/// <summary>
/// Maps the drives one scan found onto persistent drive ids, so history, lifetime counters and
/// per-drive settings follow the physical drive rather than its Windows disk number. Windows can
/// give a drive another number after a reconnect or restart, and give its old number to a
/// different drive.
///
/// In order: a drive keeps the row that holds its own unique id. Next, a row matching its serial
/// number, size and model: at the drive's current number first, and at another number only when no
/// other drive in the scan reports that serial and the match is not a tie between rows known to be
/// different drives. Next, the row last seen at its disk number, but only when its counter instance
/// (number and volume letters) is unchanged and nothing about the row contradicts the drive.
/// Otherwise a drive Windows described gets a new id, and a drive the scan read nothing about (the
/// Windows storage query failed) stays unresolved: a failed query is not evidence of a replacement,
/// and not of continuity either. Two drives in one scan never share a row.
/// </summary>
internal static class DiskIdentityResolver
{
    public static DiskResolution Resolve(IReadOnlyList<KnownDisk> known, IReadOnlyList<DiskInfo> detected)
    {
        ArgumentNullException.ThrowIfNull(known);
        ArgumentNullException.ThrowIfNull(detected);

        var shared = FindSharedUniqueIds(known, detected);
        var serialCounts = CountBy(detected.Where(disk => disk.HasStorageMetadata && IsUsableSerial(disk.SerialNumber))
            .Select(disk => disk.SerialNumber));
        bool HasOwnId(DiskInfo disk) => disk.HasStorageMetadata
            && !string.IsNullOrWhiteSpace(disk.UniqueId)
            && !shared.Contains(disk.UniqueId.Trim());
        bool HasOwnSerial(DiskInfo disk) => disk.HasStorageMetadata
            && IsUsableSerial(disk.SerialNumber)
            && serialCounts[disk.SerialNumber.Trim()] == 1;

        var assigned = new DiskAssignment?[detected.Count];
        var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Assign(int index, KnownDisk row)
        {
            claimed.Add(row.DiskId);
            assigned[index] = new DiskAssignment(detected[index], row.DiskId, IsNew: false, HasOwnId(detected[index]));
        }

        // Rows this drive's serial number matches, with the same size and model. A drive with its own
        // unique id never takes a row that recorded a unique id; any other drive never takes a row
        // whose unique id contradicts the one it reported.
        IEnumerable<KnownDisk> SerialRows(DiskInfo disk) => known.Where(row => !claimed.Contains(row.DiskId)
            && SameSerial(row.Serial, disk.SerialNumber)
            && !SizesDiffer(row.SizeBytes, disk.SizeBytes)
            && !ModelsDiffer(row.FriendlyName, disk.FriendlyName)
            && (string.IsNullOrWhiteSpace(row.UniqueId) || (!HasOwnId(disk) && !UniqueIdsContradict(row, disk))));

        // 1. The row that holds this drive's own unique id.
        for (int i = 0; i < detected.Count; i++)
        {
            if (!HasOwnId(detected[i]))
                continue;
            var row = known.FirstOrDefault(row => !claimed.Contains(row.DiskId) && SameText(row.UniqueId, detected[i].UniqueId));
            if (row is not null)
                Assign(i, row);
        }

        // 2a. A row with this drive's serial number, at the drive's current number.
        for (int i = 0; i < detected.Count; i++)
        {
            var disk = detected[i];
            if (assigned[i] is not null || !disk.HasStorageMetadata || !IsUsableSerial(disk.SerialNumber))
                continue;
            var row = SerialRows(disk).FirstOrDefault(row => row.DeviceNumber == disk.DeviceNumber);
            if (row is not null)
                Assign(i, row);
        }

        // 2b. A row with this drive's serial number at another number, when no other drive in the scan
        //     reports that serial. Rows recorded before unique ids were stored can share a serial when
        //     the drive moved between numbers, and the most recently seen one keeps its history; but
        //     rows that recorded unique ids are different drives, and a tie between them is no answer.
        for (int i = 0; i < detected.Count; i++)
        {
            var disk = detected[i];
            if (assigned[i] is not null || !HasOwnSerial(disk))
                continue;
            var rows = SerialRows(disk).ToList();
            if (rows.Count == 1)
                Assign(i, rows[0]);
            else if (rows.Count > 1 && rows.All(row => string.IsNullOrWhiteSpace(row.UniqueId)))
                Assign(i, rows.MaxBy(row => row.LastSeenUnix)!);
        }

        // 3. The row last seen at this disk number, when the counter instance is unchanged and nothing
        //    about the row contradicts the drive. Nothing here identifies the drive positively, so a
        //    changed instance (other volume letters) is treated as a possibly different drive.
        for (int i = 0; i < detected.Count; i++)
        {
            var disk = detected[i];
            if (assigned[i] is not null || disk.DeviceNumber is null)
                continue;
            var row = known.FirstOrDefault(row => !claimed.Contains(row.DiskId) && row.DeviceNumber == disk.DeviceNumber);
            if (row is not null
                && SameText(row.InstanceName, disk.InstanceName)
                && (!disk.HasStorageMetadata || !Contradicts(row, disk)))
                Assign(i, row);
        }

        // 4. A new id for a drive Windows described: its disk number when no row or reserved id uses
        //    it, else the next unused number. A drive the scan read nothing about stays unresolved.
        var usedIds = new HashSet<string>(known.Select(row => row.DiskId), StringComparer.OrdinalIgnoreCase);
        long nextId = known.Select(row => long.TryParse(row.DiskId, NumberStyles.None, CultureInfo.InvariantCulture, out long id) ? id : -1)
            .DefaultIfEmpty(-1)
            .Max() + 1;
        for (int i = 0; i < detected.Count; i++)
        {
            if (assigned[i] is not null)
                continue;
            var disk = detected[i];
            if (!disk.HasStorageMetadata)
            {
                assigned[i] = new DiskAssignment(disk, null, IsNew: false, IdentityConfirmed: false);
                continue;
            }

            string? preferred = disk.DeviceNumber?.ToString(CultureInfo.InvariantCulture);
            string id;
            if (preferred is not null && !usedIds.Contains(preferred))
            {
                id = preferred;
            }
            else
            {
                while (usedIds.Contains(nextId.ToString(CultureInfo.InvariantCulture)))
                    nextId++;
                id = nextId.ToString(CultureInfo.InvariantCulture);
            }
            usedIds.Add(id);
            assigned[i] = new DiskAssignment(disk, id, IsNew: true, HasOwnId(disk));
        }

        return new DiskResolution(assigned.Select(assignment => assignment!.Value).ToList(), shared);
    }

    /// <summary>
    /// Unique ids that do not identify one drive: reported by two drives in this scan, held by two
    /// rows, or held by a row whose serial, or whose capacity or model without a matching serial,
    /// shows it is a different drive from the one now reporting the id.
    /// </summary>
    private static HashSet<string> FindSharedUniqueIds(IReadOnlyList<KnownDisk> known, IReadOnlyList<DiskInfo> detected)
    {
        var shared = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, count) in CountBy(detected.Where(disk => disk.HasStorageMetadata).Select(disk => disk.UniqueId)))
            if (count > 1)
                shared.Add(id);
        foreach (var (id, count) in CountBy(known.Select(row => row.UniqueId ?? "")))
            if (count > 1)
                shared.Add(id);
        foreach (var disk in detected.Where(disk => disk.HasStorageMetadata && !string.IsNullOrWhiteSpace(disk.UniqueId)))
        {
            var holder = known.FirstOrDefault(row => SameText(row.UniqueId, disk.UniqueId));
            if (holder is not null
                && (SerialsConflict(holder, disk)
                    || (!SameSerial(holder.Serial, disk.SerialNumber)
                        && (SizesDiffer(holder.SizeBytes, disk.SizeBytes) || ModelsDiffer(holder.FriendlyName, disk.FriendlyName)))))
                shared.Add(disk.UniqueId.Trim());
        }
        return shared;
    }

    /// <summary>
    /// True for a serial number that can tell drives apart. Bridges and virtual disks often report
    /// nothing, or a placeholder such as "0000000000000000".
    /// </summary>
    internal static bool IsUsableSerial(string? serial)
    {
        var significant = (serial ?? "").Where(ch => !char.IsWhiteSpace(ch) && ch is not ('_' or '-' or '.')).ToList();
        return significant.Count >= 4 && significant.Distinct().Skip(1).Any();
    }

    private static Dictionary<string, int> CountBy(IEnumerable<string> values)
        => values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .GroupBy(value => value.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);

    private static bool SameText(string? left, string? right)
        => !string.IsNullOrWhiteSpace(left) && !string.IsNullOrWhiteSpace(right)
            && string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);

    private static bool SameSerial(string? stored, string? detected)
        => IsUsableSerial(stored) && IsUsableSerial(detected) && SameText(stored, detected);

    private static bool SerialsConflict(KnownDisk row, DiskInfo disk)
        => IsUsableSerial(row.Serial) && IsUsableSerial(disk.SerialNumber) && !SameSerial(row.Serial, disk.SerialNumber);

    private static bool SizesDiffer(long stored, long detected) => stored > 0 && detected > 0 && stored != detected;

    private static bool ModelsDiffer(string? stored, string? detected)
        => !string.IsNullOrWhiteSpace(stored) && !string.IsNullOrWhiteSpace(detected) && !SameText(stored, detected);

    private static bool UniqueIdsContradict(KnownDisk row, DiskInfo disk)
        => !string.IsNullOrWhiteSpace(row.UniqueId) && !string.IsNullOrWhiteSpace(disk.UniqueId)
            && !SameText(row.UniqueId, disk.UniqueId);

    /// <summary>
    /// Anything that shows the row is another drive: a different unique id, serial or capacity, or a
    /// different model when the serial numbers cannot decide.
    /// </summary>
    private static bool Contradicts(KnownDisk row, DiskInfo disk)
        => UniqueIdsContradict(row, disk)
            || SerialsConflict(row, disk)
            || SizesDiffer(row.SizeBytes, disk.SizeBytes)
            || (!(IsUsableSerial(row.Serial) && IsUsableSerial(disk.SerialNumber)) && ModelsDiffer(row.FriendlyName, disk.FriendlyName));
}
