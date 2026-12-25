namespace DiskActivityMonitor.Core.Models;

/// <summary>Physical media classification reported by the storage subsystem.</summary>
public enum DiskMediaType
{
    Unknown = 0,
    Hdd = 3,
    Ssd = 4,
    Scm = 5, // Storage-class memory (e.g. Intel Optane)

    /// <summary>
    /// Presented by software rather than by a device: a RAM disk, or a mounted disk image such as a
    /// VHD. Windows has no media type for these, so the value is this app's own.
    /// </summary>
    Virtual = 100,
}

/// <summary>
/// Metadata about a physical disk, correlating the PhysicalDisk performance-counter
/// instance (e.g. "0 C:") with storage information from WMI (media type, size, serial).
/// </summary>
public sealed class DiskInfo
{
    /// <summary>
    /// Persistent id of this physical drive in the database and per-drive settings. It follows the
    /// drive when Windows gives it another disk number, and a different drive at a reused number gets
    /// its own id. A drive first recorded before identities were tracked keeps the Windows disk number
    /// it had then, e.g. "0". Use <see cref="DeviceNumber"/> to reach the device.
    /// </summary>
    public required string DiskId { get; init; }

    /// <summary>The raw PhysicalDisk perf-counter instance name, e.g. "0 C:".</summary>
    public required string InstanceName { get; init; }

    /// <summary>
    /// Current Windows disk number (<c>\\.\PhysicalDriveN</c>), or null when the collector's latest
    /// scan did not find this drive. Windows can renumber disks across reconnects and restarts.
    /// </summary>
    public int? DeviceNumber { get; set; }

    /// <summary>Windows' persistent device identifier (MSFT_PhysicalDisk.UniqueId), or empty when not reported.</summary>
    public string UniqueId { get; set; } = "";

    /// <summary>
    /// True when this record came from a scan that read the drive's Windows storage metadata
    /// (name, media type, size, serial and unique id). False when that query failed, so those
    /// fields are blank because they are unknown, not because the drive has none.
    /// </summary>
    public bool HasStorageMetadata { get; set; }

    /// <summary>
    /// True when the scan did not ask the drive for SMART data because it is not monitored. Its wear
    /// and lifetime totals are then blank because they were not read, not because the drive has none,
    /// and the repository keeps the stored ones. Not persisted.
    /// </summary>
    public bool SmartNotRead { get; set; }

    /// <summary>Friendly model name from WMI, e.g. "Samsung SSD 990 PRO 2TB".</summary>
    public string FriendlyName { get; set; } = "";

    /// <summary>Mounted volume letters served by this disk, e.g. "C: D:".</summary>
    public string Volumes { get; set; } = "";

    public DiskMediaType MediaType { get; set; } = DiskMediaType.Unknown;

    public long SizeBytes { get; set; }

    public string SerialNumber { get; set; } = "";

    /// <summary>SMART-reported percentage of rated write endurance consumed (0-100), or null if the drive does not report it / access was denied.</summary>
    public int? WearPercent { get; set; }

    /// <summary>
    /// Total host bytes written over the drive's entire lifetime, read from the device itself
    /// (NVMe "Data Units Written" or ATA SMART attribute 241). Null when the drive does not
    /// expose it. Unlike the perf-counter totals, this survives reboots and OS reinstalls.
    /// </summary>
    public long? LifetimeBytesWritten { get; set; }

    /// <summary>Total host bytes read over the drive's lifetime (NVMe "Data Units Read" / ATA attribute 242), or null.</summary>
    public long? LifetimeBytesRead { get; set; }

    /// <summary>
    /// True when the lifetime totals come from ATA SMART attributes 241/242. They are read as 512-byte
    /// LBAs, but some vendors count 32 MiB or GiB units there, so the repository does not store a total
    /// that claims less than half of what the monitor itself recorded for the drive. Not persisted.
    /// </summary>
    public bool LifetimeFromAtaAttributes { get; set; }

    public bool IsSsd => MediaType is DiskMediaType.Ssd or DiskMediaType.Scm;

    /// <summary>True when the collector's latest scan found this drive attached.</summary>
    public bool IsAttached => DeviceNumber is not null;

    /// <summary>
    /// Whether the drive is monitored while the user has not chosen: only a drive known to be an SSD is,
    /// because writes are what wears one out. The drive Windows runs from is monitored whatever it is, as
    /// a RAID controller or a virtual machine can hide that it is an SSD.
    /// </summary>
    public bool MonitoredByDefault
        => MediaType is DiskMediaType.Ssd or DiskMediaType.Scm || HoldsVolume(WindowsVolume);

    private static string WindowsVolume => Environment.GetEnvironmentVariable("SystemDrive") ?? "";

    private bool HoldsVolume(string volume)
    {
        string letter = volume.Trim().TrimEnd('\\');
        return letter.Length > 0
            && Volumes.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Contains(letter, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>"Disk N" with the current Windows disk number, or with the stored id when the drive is not attached.</summary>
    public string DiskLabel => DeviceNumber is int number ? CoreText.F("Disk_Label", number) : CoreText.F("Disk_Label", DiskId);

    public string DisplayName =>
        string.IsNullOrWhiteSpace(Volumes)
            ? (string.IsNullOrWhiteSpace(FriendlyName) ? DiskLabel : FriendlyName)
            : $"{Volumes.Trim()}  ({(string.IsNullOrWhiteSpace(FriendlyName) ? DiskLabel : FriendlyName)})";

    /// <summary>
    /// The drive to show when the user has not picked one, among attached drives (recorded drives
    /// that are not attached only when none is): the SSD that holds the Windows drive, else the first
    /// SSD, else the drive that holds Windows, else the first drive. <paramref name="preferredDiskId"/>
    /// wins while that drive is attached. <paramref name="systemDrive"/> defaults to %SystemDrive%.
    /// </summary>
    public static DiskInfo? PickPrimary(IReadOnlyList<DiskInfo> disks, string? preferredDiskId = null, string? systemDrive = null)
    {
        ArgumentNullException.ThrowIfNull(disks);
        if (!string.IsNullOrWhiteSpace(preferredDiskId)
            && disks.FirstOrDefault(disk => disk.IsAttached && string.Equals(disk.DiskId, preferredDiskId.Trim(), StringComparison.OrdinalIgnoreCase)) is DiskInfo preferred)
            return preferred;

        bool HoldsSystem(DiskInfo disk) => disk.HoldsVolume(systemDrive ?? WindowsVolume);

        var attached = disks.Where(disk => disk.IsAttached).ToList();
        var candidates = attached.Count > 0 ? attached : disks;
        return candidates.FirstOrDefault(disk => disk.IsSsd && HoldsSystem(disk))
            ?? candidates.FirstOrDefault(disk => disk.IsSsd)
            ?? candidates.FirstOrDefault(HoldsSystem)
            ?? candidates.FirstOrDefault();
    }
}
