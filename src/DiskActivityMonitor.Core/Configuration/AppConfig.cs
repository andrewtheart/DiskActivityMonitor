using System.Text.Json;
using System.Text.Json.Serialization;
using DiskActivityMonitor.Core.Models;

namespace DiskActivityMonitor.Core.Configuration;

/// <summary>What identified a physical drive when a per-drive setting was saved for it.</summary>
public sealed class DiskIdentity
{
    public string UniqueId { get; set; } = "";
    public string Serial { get; set; } = "";
    public long SizeBytes { get; set; }
    public string Model { get; set; } = "";

    /// <summary>The identifying fields of a drive record.</summary>
    public static DiskIdentity Of(DiskInfo disk)
    {
        ArgumentNullException.ThrowIfNull(disk);
        return new DiskIdentity
        {
            UniqueId = disk.UniqueId ?? "",
            Serial = disk.SerialNumber ?? "",
            SizeBytes = disk.SizeBytes,
            Model = disk.FriendlyName ?? "",
        };
    }

    public DiskIdentity Clone() => new()
    {
        UniqueId = UniqueId ?? "",
        Serial = Serial ?? "",
        SizeBytes = SizeBytes,
        Model = Model ?? "",
    };

    /// <summary>
    /// True when the two cannot be the same drive: they report different unique ids or serials, or,
    /// without a matching serial, a different capacity or model. A field only one of them has
    /// decides nothing.
    /// </summary>
    public bool Contradicts(DiskIdentity other)
    {
        ArgumentNullException.ThrowIfNull(other);
        static bool Differ(string? a, string? b) => !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b)
            && !string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
        static bool Same(string? a, string? b) => !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b)
            && string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

        if (Differ(UniqueId, other.UniqueId) || Differ(Serial, other.Serial))
            return true;
        if (Same(Serial, other.Serial))
            return false;
        return (SizeBytes > 0 && other.SizeBytes > 0 && SizeBytes != other.SizeBytes) || Differ(Model, other.Model);
    }

    /// <summary>This identity with the fields it lacks taken from <paramref name="known"/>.</summary>
    public DiskIdentity FilledFrom(DiskIdentity known)
    {
        ArgumentNullException.ThrowIfNull(known);
        return new DiskIdentity
        {
            UniqueId = string.IsNullOrWhiteSpace(UniqueId) ? known.UniqueId ?? "" : UniqueId,
            Serial = string.IsNullOrWhiteSpace(Serial) ? known.Serial ?? "" : Serial,
            SizeBytes = SizeBytes > 0 ? SizeBytes : known.SizeBytes,
            Model = string.IsNullOrWhiteSpace(Model) ? known.Model ?? "" : Model,
        };
    }
}

public enum EnduranceAlertTimeUnit
{
    Days,
    Months,
    Years,
}

public sealed class EnduranceAlertThreshold
{
    public bool EnableProjectedLife { get; set; } = true;
    public double RemainingLifeValue { get; set; } = 1;
    public EnduranceAlertTimeUnit RemainingLifeUnit { get; set; } = EnduranceAlertTimeUnit.Years;
    public bool EnableRemainingPercent { get; set; } = true;
    public double RemainingPercent { get; set; } = 20;

    private bool? _enableTbwConsumed;
    private double? _tbwConsumedPercent;

    // Profiles saved before 1.4.18 applied RemainingPercent to TBW consumption; inherit that choice.
    public bool EnableTbwConsumed
    {
        get => _enableTbwConsumed ?? EnableRemainingPercent;
        set => _enableTbwConsumed = value;
    }

    public double TbwConsumedPercent
    {
        get => _tbwConsumedPercent ?? 100 - RemainingPercent;
        set => _tbwConsumedPercent = value;
    }

    [JsonIgnore]
    public double RemainingLifeDays => RemainingLifeUnit switch
    {
        EnduranceAlertTimeUnit.Days => RemainingLifeValue,
        EnduranceAlertTimeUnit.Months => RemainingLifeValue * (365.25 / 12.0),
        _ => RemainingLifeValue * 365.25,
    };
}

/// <summary>
/// User-tunable settings shared by the collector and tray app. Persisted as JSON at
/// <see cref="Paths.ConfigPath"/>. Byte thresholds use decimal SI units in the file
/// (1 GB = 1,000,000,000 bytes) and are converted to bytes by the alert engine.
/// </summary>
public sealed class AppConfig
{
    /// <summary>How often the collector reads the performance counters, in seconds.</summary>
    public int SampleIntervalSeconds { get; set; } = 5;

    /// <summary>How often the tray dashboard re-reads the database and redraws tables, graphs and stats, in seconds.</summary>
    public int DashboardRefreshSeconds { get; set; } = 15;

    /// <summary>How many minutes of granular disk samples the live graph retains.</summary>
    public int LiveGraphRetentionMinutes { get; set; } = 15;

    /// <summary>How many days of minute-level history to keep before pruning.</summary>
    public int RetentionDays { get; set; } = 365;

    /// <summary>Only attribute writes to processes that exceed this many MB/min (noise filter).</summary>
    public double ProcessMinMbPerMinute { get; set; } = 0.5;

    /// <summary>
    /// Record which individual files each process writes, so opaque writers (notably the kernel
    /// <c>System</c> process) can be explained. Requires the ETW collector.
    /// </summary>
    public bool TrackFileTargets { get; set; } = true;

    /// <summary>How many of the busiest files per process are stored for each minute.</summary>
    public int FileTargetsPerProcessPerMinute { get; set; } = 15;

    /// <summary>Only list a file individually when it received at least this many KB in the minute.</summary>
    public double FileTargetMinKbPerMinute { get; set; } = 64;

    /// <summary>How many days of per-file history to keep. Far more numerous than the process rollup.</summary>
    public int FileTargetRetentionDays { get; set; } = 30;

    /// <summary>Maximum number of distinct files tracked in memory between samples.</summary>
    public int FileTargetTrackingLimit { get; set; } = 20000;

    /// <summary>Process/file rows appended per page in the all-disk file activity view.</summary>
    public int FileTargetPageSize { get; set; } = 100;

    /// <summary>Warn when the monitoring database grows past this many gigabytes.</summary>
    public double DatabaseSizeWarnGb { get; set; } = 1;

    /// <summary>Raise the database-size warning at most once per this many hours.</summary>
    public int DatabaseSizeAlertCooldownHours { get; set; } = 12;

    /// <summary>
    /// Language code (see <see cref="Localization.AppLanguages"/>) the collector writes alert titles
    /// and messages in. The tray sets it to the language its user chose; null or unknown means the
    /// Windows display language of the service account.
    /// </summary>
    public string? AlertLanguage { get; set; }

    /// <summary>
    /// Extensions (without a leading dot) whose files are never opened for live tailing, because
    /// their contents are not text. Seeded from Yagu's binary, skip and archive extension defaults.
    /// </summary>
    public string BinaryExtensions { get; set; } = DefaultBinaryExtensions;

    /// <summary>How many trailing lines the live file tail shows when it first opens.</summary>
    public int TailInitialLines { get; set; } = 200;

    /// <summary>Maximum number of lines the live file tail keeps in memory.</summary>
    public int TailMaxLines { get; set; } = 5000;

    /// <summary>Maximum KiB decoded by one initial or incremental live-tail read.</summary>
    public int TailMaxReadKb { get; set; } = 512;

    /// <summary>Approximate maximum KiB of decoded UTF-16 text retained by the live-tail viewer.</summary>
    public int TailMaxBufferKb { get; set; } = 1024;

    /// <summary>
    /// Default non-text extensions, merged from Yagu's <c>DefaultBinaryExtensions</c>,
    /// <c>DefaultSkipExtensions</c> and <c>DefaultArchiveExtensions</c> lists so that executables,
    /// media, databases and archives are all excluded from live tailing.
    /// </summary>
    public const string DefaultBinaryExtensions =
        "exe;dll;pdb;obj;lib;so;dylib;com;scr;sys;drv;ocx;cpl;mui;winmd;pri;cat;res;resources;" +
        "o;a;lo;la;ilk;iobj;ipdb;exp;pyc;pyo;class;dex;wasm;" +
        "png;jpg;jpeg;gif;bmp;ico;tif;tiff;webp;svg;mp3;mp4;avi;mov;wmv;flv;mkv;wav;ogg;flac;" +
        "m4a;webm;heic;heif;avif;woff;woff2;ttf;eot;otf;pdf;doc;xls;ppt;" +
        "bin;dat;db;db3;sqlite;sqlite3;edb;mdb;accdb;ldb;sdf;cache;tmp;bak;etl;evtx;dmp;mdmp;" +
        "hdmp;hprof;vhd;vhdx;vmdk;pak;usm;bundle;assets;" +
        "zip;jar;war;ear;nupkg;vsix;apk;aab;aar;appx;msix;appxbundle;msixbundle;docx;xlsx;pptx;" +
        "odt;ods;odp;epub;whl;gz;tar;7z;rar;bz2;xz;iso;cab;msi;tgz;tbz2;txz;zst;zstd;br;lz4;lzma";

    /// <summary>Alert when an SSD exceeds this many GB written in a rolling 1-hour window.</summary>
    public double SsdWarnGbPerHour { get; set; } = 10;

    /// <summary>Alert when an SSD exceeds this many GB written in a rolling 24-hour window.</summary>
    public double SsdWarnGbPerDay { get; set; } = 100;

    /// <summary>Critical alert when an SSD exceeds this many GB written in a rolling 24-hour window.</summary>
    public double SsdCriticalGbPerDay { get; set; } = 250;

    /// <summary>Alert when a single process writes more than this many GB in a rolling 1-hour window.</summary>
    public double ProcessWarnGbPerHour { get; set; } = 5;

    /// <summary>Alert when all processes combined write more than this many GB in a rolling 1-hour window.</summary>
    public double AllProcessesWarnGbPerHour { get; set; } = 20;

    /// <summary>Minimum minutes between repeat alerts for the same rule + scope.</summary>
    public int AlertCooldownMinutes { get; set; } = 5;

    /// <summary>Monitor the Windows System log for Disk event 11 controller errors.</summary>
    public bool EnableControllerErrorAlerts { get; set; } = true;

    /// <summary>Trailing window, in days, used to count Disk event 11 controller errors.</summary>
    public int ControllerErrorWindowDays { get; set; } = 14;

    /// <summary>Raise a warning after this many controller errors occur inside the trailing window.</summary>
    public int ControllerErrorWarnCount { get; set; } = 3;

    /// <summary>Raise a critical alert after this many controller errors occur inside the trailing window.</summary>
    public int ControllerErrorCriticalCount { get; set; } = 10;

    /// <summary>
    /// Per-disk manufacturer TBW (terabytes-written) endurance rating override, keyed by disk
    /// id. When a disk has no entry, <see cref="DefaultSsdTbw"/> is used instead.
    /// </summary>
    public Dictionary<string, double> DiskTbwRatings { get; set; } = new();

    /// <summary>
    /// Conservative lower TBW estimate applied to SSDs without an explicit per-disk rating.
    /// </summary>
    public double DefaultSsdTbw { get; set; } = 150;

    /// <summary>
    /// Optional upper bound of the default TBW range. When set (and greater than
    /// <see cref="DefaultSsdTbw"/>), endurance figures are shown as a range. Null = single value.
    /// </summary>
    public double? DefaultSsdTbwUpper { get; set; } = 600;

    /// <summary>
    /// Optional per-disk upper bound of the TBW range, keyed by disk id. When present (and greater
    /// than the lower rating), endurance percentages and projections are reported as a range.
    /// </summary>
    public Dictionary<string, double> DiskTbwRatingsUpper { get; set; } = new();

    /// <summary>Warn when the projected time to reach a drive's TBW drops below this many years.</summary>
    public double TbwProjectionWarnYears { get; set; } = 2;

    /// <summary>Raise a critical alert when projected time to TBW drops below this many years.</summary>
    public double TbwProjectionCriticalYears { get; set; } = 1;

    /// <summary>Minimum recent monitoring coverage required for calendar-rate and endurance projections.</summary>
    public double HighCoveragePercent { get; set; } = 90;

    /// <summary>Rolling history window used to assess endurance projection coverage, in days.</summary>
    public int EnduranceCoverageWindowDays { get; set; } = 7;

    /// <summary>Warn when a drive's SMART-reported endurance used (percentage) reaches this level.</summary>
    public double SsdWearWarnPercent { get; set; } = 90;

    /// <summary>Default endurance warning applied to every SSD without a per-disk override.</summary>
    public EnduranceAlertThreshold DefaultEnduranceAlert { get; set; } = new();

    /// <summary>Per-disk endurance warning profiles keyed by physical disk id.</summary>
    public Dictionary<string, EnduranceAlertThreshold> DiskEnduranceAlertOverrides { get; set; } = new();

    /// <summary>
    /// The physical drive each per-drive setting was saved for, keyed by disk id. The ids live in the
    /// monitoring database; with this record a new database gives the same drive the same id, and
    /// never gives that id to another drive, so per-drive settings kept across a database reset still
    /// follow their drives.
    /// </summary>
    public Dictionary<string, DiskIdentity> DiskIdentities { get; set; } = new();

    /// <summary>
    /// The drives the user chose to monitor (true) or to leave out (false), by disk id. Any other drive
    /// follows <see cref="DiskInfo.MonitoredByDefault"/>. The collector does not ask a drive that is not
    /// monitored for SMART data, record its activity, count files on it in the per-process totals, or
    /// raise drive alerts for it. <see cref="DiskIdentities"/> keeps each id on its physical drive.
    /// </summary>
    public Dictionary<string, bool> DiskMonitoring { get; set; } = new();

    /// <summary>True when the drive is monitored, by the user's choice or else by default for its type.</summary>
    public bool IsDiskMonitored(DiskInfo disk) => IsDiskMonitored(disk.DiskId, disk);

    /// <summary>As above, for a scanned drive whose record does not carry its persistent id yet.</summary>
    public bool IsDiskMonitored(string diskId, DiskInfo disk)
        => DiskMonitoring.TryGetValue(diskId, out bool monitored) ? monitored : disk.MonitoredByDefault;

    /// <summary>The drives in <paramref name="disks"/> that are monitored.</summary>
    public List<DiskInfo> MonitoredDisks(IEnumerable<DiskInfo> disks) => disks.Where(IsDiskMonitored).ToList();

    /// <summary>
    /// The drives a view covers when the user has not picked one: the monitored ones, or all of them when
    /// none is monitored, so their history can still be shown.
    /// </summary>
    public IReadOnlyList<DiskInfo> DisksToShow(IReadOnlyList<DiskInfo> disks)
    {
        var monitored = MonitoredDisks(disks);
        return monitored.Count > 0 ? monitored : disks;
    }

    /// <summary>Records the user's choice to monitor a drive or leave it out, and which physical drive its id means.</summary>
    public void SetDiskMonitored(DiskInfo disk, bool monitored)
    {
        ArgumentNullException.ThrowIfNull(disk);
        DiskMonitoring[disk.DiskId] = monitored;
        RememberDiskIdentity(disk);
    }

    /// <summary>
    /// Records which physical drive <paramref name="disk"/>'s per-drive settings belong to. Fields the
    /// record lacks now (a scan without the serial, say) are kept from an earlier record of the same
    /// drive, so a weaker record never replaces a stronger one.
    /// </summary>
    public void RememberDiskIdentity(DiskInfo disk)
    {
        ArgumentNullException.ThrowIfNull(disk);
        var identity = DiskIdentity.Of(disk);
        if (DiskIdentities.TryGetValue(disk.DiskId, out DiskIdentity? known) && known is not null && !identity.Contradicts(known))
            identity = identity.FilledFrom(known);
        DiskIdentities[disk.DiskId] = identity;
    }

    public EnduranceAlertThreshold EffectiveEnduranceAlert(string diskId)
        => CloneEnduranceAlert(
            DiskEnduranceAlertOverrides.TryGetValue(diskId, out EnduranceAlertThreshold? threshold)
                ? threshold
                : DefaultEnduranceAlert);

    public static EnduranceAlertThreshold CloneEnduranceAlert(EnduranceAlertThreshold? source)
    {
        source ??= new EnduranceAlertThreshold();
        return new EnduranceAlertThreshold
        {
            EnableProjectedLife = source.EnableProjectedLife,
            RemainingLifeValue = double.IsFinite(source.RemainingLifeValue)
                ? Math.Max(0, source.RemainingLifeValue)
                : 1,
            RemainingLifeUnit = Enum.IsDefined(source.RemainingLifeUnit)
                ? source.RemainingLifeUnit
                : EnduranceAlertTimeUnit.Years,
            EnableRemainingPercent = source.EnableRemainingPercent,
            RemainingPercent = double.IsFinite(source.RemainingPercent)
                ? Math.Clamp(source.RemainingPercent, 0, 100)
                : 20,
            EnableTbwConsumed = source.EnableTbwConsumed,
            TbwConsumedPercent = double.IsFinite(source.TbwConsumedPercent)
                ? Math.Clamp(source.TbwConsumedPercent, MinTbwConsumedPercent, MaxTbwConsumedPercent)
                : 80,
        };
    }

    /// <summary>Accepted range for the TBW-consumption alert percentage.</summary>
    public const double MinTbwConsumedPercent = 1;
    public const double MaxTbwConsumedPercent = 1000;

    /// <summary>True when the user configured this disk's TBW rating, rather than relying on the assumed default.</summary>
    public bool HasConfiguredTbw(string diskId)
        => DiskTbwRatings.TryGetValue(diskId, out var t) && t > 0;

    /// <summary>Returns the effective TBW rating for a disk: its per-disk override, else the default.</summary>
    public double EffectiveTbw(string diskId)
        => DiskTbwRatings.TryGetValue(diskId, out var t) && t > 0 ? t : DefaultSsdTbw;

    /// <summary>
    /// Returns the optional upper bound of a disk's TBW range (per-disk override, else the global
    /// default upper), or null when no range is configured or the upper does not exceed the lower.
    /// </summary>
    public double? EffectiveTbwUpper(string diskId)
    {
        double lower = EffectiveTbw(diskId);
        if (DiskTbwRatingsUpper.TryGetValue(diskId, out var u) && u > lower) return u;
        if (DiskTbwRatings.TryGetValue(diskId, out var perDisk) && perDisk > 0) return null;
        if (DefaultSsdTbwUpper is double d && d > lower) return d;
        return null;
    }

    [JsonIgnore]
    public static JsonSerializerOptions SerializerOptions { get; } = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };
}
