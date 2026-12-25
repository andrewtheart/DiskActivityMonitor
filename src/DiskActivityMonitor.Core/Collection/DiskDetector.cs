using System.Management;
using DiskActivityMonitor.Core.Models;

namespace DiskActivityMonitor.Core.Collection;

/// <summary>
/// Discovers physical disks and classifies them (SSD vs HDD) using the Windows Storage
/// WMI provider (MSFT_PhysicalDisk). Correlates with PhysicalDisk performance-counter
/// instance names so trend data and media type line up.
/// </summary>
public static class DiskDetector
{
    private sealed record DiskMeta(string FriendlyName, ushort RawMediaType, uint? SpindleSpeed, long Size, string Serial, ushort BusType, string UniqueId, ManagementObject Storage);

    /// <summary>
    /// Builds <see cref="DiskInfo"/> records from PhysicalDisk perf-counter instance names
    /// (e.g. "0 C:", "1 D: E:"), enriched with WMI media-type / model / serial / unique-id data.
    /// The "_Total" instance is ignored by callers. Each record's <see cref="DiskInfo.DiskId"/> is
    /// its Windows disk number until the repository binds it to the drive's persistent id
    /// (<see cref="DiskActivityMonitor.Core.Data.MonitorRepository.RegisterDetectedDisks"/>).
    /// <paramref name="findUnmonitored"/> gets the identified drives before any of them is asked for
    /// SMART data, and returns the disk numbers of those not to ask.
    /// </summary>
    public static List<DiskInfo> BuildDiskMap(
        IEnumerable<string> instanceNames,
        Func<IReadOnlyList<DiskInfo>, IReadOnlySet<int>>? findUnmonitored = null)
    {
        var instances = new List<(int Number, string Instance, string Volumes)>();
        var volumeDisks = VolumeDisks.Read();
        foreach (var instance in instanceNames)
        {
            if (string.Equals(instance, "_Total", StringComparison.OrdinalIgnoreCase))
                continue;
            var (diskId, volumes) = ParseInstance(instance);
            if (diskId is null || !int.TryParse(diskId, out var driveNumber)) continue;
            if (instances.Any(item => item.Number == driveNumber)) continue;
            instances.Add((driveNumber, instance, VolumeDisks.LettersOn(driveNumber, volumeDisks, volumes)));
        }

        var meta = QueryWmiMeta(instances.Select(item => item.Number).ToList());
        try
        {
            var result = IdentifyDisks(instances, meta);
            var unmonitored = findUnmonitored?.Invoke(result);
            foreach (var info in result)
            {
                if (unmonitored?.Contains(info.DeviceNumber!.Value) == true)
                    info.SmartNotRead = true;
                else
                    ReadSmartData(info, meta.GetValueOrDefault(info.DeviceNumber!.Value));
            }
            return result;
        }
        finally
        {
            foreach (var disk in meta.Values)
                disk.Storage.Dispose();
        }
    }

    private static List<DiskInfo> IdentifyDisks(
        IEnumerable<(int Number, string Instance, string Volumes)> instances,
        IReadOnlyDictionary<int, DiskMeta> meta)
    {
        var result = new List<DiskInfo>();
        foreach (var (driveNumber, instance, volumes) in instances)
        {
            var info = new DiskInfo
            {
                DiskId = driveNumber.ToString(System.Globalization.CultureInfo.InvariantCulture),
                InstanceName = instance,
                Volumes = volumes,
                DeviceNumber = driveNumber,
            };

            meta.TryGetValue(driveNumber, out var m);
            if (m is not null)
            {
                info.FriendlyName = m.FriendlyName;
                info.MediaType = IsVirtual(m.BusType, () => DiskDeviceTree.IsSoftwareDisk(driveNumber))
                    ? DiskMediaType.Virtual
                    : ClassifyMedia(m.RawMediaType, m.SpindleSpeed, m.BusType,
                        () => StorageProperties.QueryIncursSeekPenalty(driveNumber));
                info.SizeBytes = m.Size;
                info.SerialNumber = m.Serial;
                info.UniqueId = m.UniqueId;
                info.HasStorageMetadata = true;
            }

            result.Add(info);
        }

        return result;
    }

    private static void ReadSmartData(DiskInfo info, DiskMeta? meta)
    {
        info.WearPercent = meta is null ? null : TryReadWear(meta.Storage);

        // Read the drive's own lifetime write/read totals (NVMe Data Units / ATA 241-242).
        // This is the authoritative endurance figure; the NVMe wear % refines the WMI value.
        // The ATA pass-through needs a raw read/write disk handle that Windows Controlled Folder
        // Access blocks (with a user notification) on USB / virtual disks, so it is only allowed
        // for internal ATA/SATA drives. NVMe is read via a harmless zero-access query regardless.
        bool allowAta = meta is not null && SupportsAtaSmart(meta.BusType);
        var life = SmartLifetimeReader.Read(info.DeviceNumber!.Value, allowAta);
        if (life is { } l)
        {
            info.LifetimeBytesWritten = l.BytesWritten > 0 ? l.BytesWritten : null;
            info.LifetimeBytesRead = l.BytesRead > 0 ? l.BytesRead : null;
            info.LifetimeFromAtaAttributes = l.FromAtaAttributes;
            info.WearPercent = l.PercentUsed ?? info.WearPercent;
        }
    }

    private static (string? DiskId, string Volumes) ParseInstance(string instance)
    {
        return TryParseInstance(instance, out var id, out var vol) ? (id, vol) : (null, "");
    }

    /// <summary>
    /// Parses a PhysicalDisk perf-counter instance name ("0 C:", "1 D: E:") into the disk
    /// number and its volume letters. Returns false for "_Total" or unparsable instances.
    /// </summary>
    public static bool TryParseInstance(string instance, out string diskId, out string volumes)
    {
        diskId = "";
        volumes = "";
        if (string.IsNullOrWhiteSpace(instance) ||
            string.Equals(instance, "_Total", StringComparison.OrdinalIgnoreCase))
            return false;

        // Instance looks like "0 C:" or "1 D: E:". Leading token is the physical disk number.
        var parts = instance.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0 || !int.TryParse(parts[0], out _)) return false;
        diskId = parts[0];
        volumes = parts.Length > 1 ? string.Join(' ', parts[1..]) : "";
        return true;
    }

    private static Dictionary<int, DiskMeta> QueryWmiMeta(IReadOnlyCollection<int> numbers)
    {
        var map = new Dictionary<int, DiskMeta>();
        try
        {
            var scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
            // MSFT_PhysicalDisk.DeviceId only names a disk within its storage subsystem. The local disk
            // number comes from this computer's storage-node associations, and a number that does not
            // name exactly one disk gets no metadata rather than another drive's identity.
            var numbersByPath = LocalDiskNumbersByPath(SmartHealthScanner.ReadLocalDiskAssociations(scope), numbers);
            if (numbersByPath.Count == 0)
                return map;

            using var searcher = new ManagementObjectSearcher(
                scope, new ObjectQuery("SELECT * FROM MSFT_PhysicalDisk"), SmartHealthScanner.BoundedEnumeration());
            using var disks = searcher.Get();
            foreach (ManagementObject mo in disks)
            {
                if (!numbersByPath.TryGetValue(mo.Path.RelativePath, out int number))
                {
                    mo.Dispose();
                    continue;
                }

                map[number] = new DiskMeta(
                    FriendlyName: mo["FriendlyName"]?.ToString()?.Trim() ?? "",
                    RawMediaType: ToUInt16(mo["MediaType"]),
                    SpindleSpeed: mo["SpindleSpeed"] is { } spindle ? Convert.ToUInt32(spindle) : null,
                    Size: (long)ToUInt64(mo["Size"]),
                    Serial: mo["SerialNumber"]?.ToString()?.Trim() ?? "",
                    BusType: ToUInt16(mo["BusType"]),
                    UniqueId: mo["UniqueId"]?.ToString()?.Trim() ?? "",
                    Storage: mo);
            }
        }
        catch
        {
            // Storage WMI provider unavailable (older OS or insufficient rights): the disks carry no
            // storage metadata, so the repository keeps what it last recorded for them.
        }
        return map;
    }

    /// <summary>
    /// Maps each MSFT_PhysicalDisk path to the local disk number it is, for the requested numbers,
    /// keeping only pairs that are unambiguous across every local association: the number names one
    /// disk and the disk holds no other number.
    /// </summary>
    internal static Dictionary<string, int> LocalDiskNumbersByPath(
        IReadOnlyList<(long DiskNumber, string PhysicalDisk)> associations,
        IEnumerable<int> numbers)
    {
        var validated = SmartHealthScanner.ValidatedLocalDisks(associations);
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (int number in numbers.Distinct())
            if (validated.TryGetValue(number, out string? path))
                result[path] = number;
        return result;
    }

    /// <summary>
    /// Classifies a drive from the media type Windows reports (MSFT_PhysicalDisk.MediaType). When
    /// Windows leaves it unspecified - typical for older hard disks that do not state a rotation
    /// rate, and for some RAID or bridge drivers - the spindle speed that comes with it is not
    /// reliable (the hard disk in issue #6 reported 0, which means solid state), so in order: a stated
    /// rotation rate means HDD; then the drive's own seek-penalty answer decides; then 0xFFFFFFFF
    /// ("rotating, speed unknown") means HDD and the NVMe bus means SSD; otherwise the type is unknown.
    /// </summary>
    internal static DiskMediaType ClassifyMedia(ushort rawMedia, uint? spindleSpeed, ushort busType, Func<bool?> incursSeekPenalty)
    {
        switch (rawMedia)
        {
            case 3: return DiskMediaType.Hdd;
            case 4: return DiskMediaType.Ssd;
            case 5: return DiskMediaType.Scm;
        }

        if (spindleSpeed is > 0 and < uint.MaxValue)
            return DiskMediaType.Hdd;
        switch (incursSeekPenalty())
        {
            case true: return DiskMediaType.Hdd;
            case false: return DiskMediaType.Ssd;
        }

        const ushort BusTypeNvme = 17;
        if (spindleSpeed == uint.MaxValue)
            return DiskMediaType.Hdd;
        return busType == BusTypeNvme ? DiskMediaType.Ssd : DiskMediaType.Unknown;
    }

    /// <summary>
    /// Whether software presents the disk. The two virtual buses, which mounted VHDs use, say so. RAM
    /// disk drivers name no bus or claim SCSI, so there the device tree decides. Any other bus is taken
    /// at its word: iSCSI, Storage Spaces and multipath disks have a software controller too, but stand
    /// for drives that Windows shows nowhere else.
    /// </summary>
    internal static bool IsVirtual(ushort busType, Func<bool?> isSoftwareDisk) => busType switch
    {
        14 or 15 => true, // Virtual, File Backed Virtual
        0 or 1 => isSoftwareDisk() == true, // Unknown, SCSI
        _ => false,
    };

    /// <summary>
    /// True only for buses where the ATA SMART pass-through is meaningful: ATAPI (2), ATA (3) and
    /// SATA (11). The pass-through opens a raw read/write disk handle, which Windows Controlled
    /// Folder Access blocks — and notifies the user about — on USB, SD and virtual disks, so it is
    /// never attempted there (those buses do not expose the ATA 241/242 lifetime attributes anyway).
    /// </summary>
    private static bool SupportsAtaSmart(ushort busType) => busType is 2 or 3 or 11;

    /// <summary>
    /// Reads the drive's SMART-derived wear indicator ("Percentage Used") via the associated
    /// MSFT_StorageReliabilityCounter. Returns 0-255 (NVMe allows values above 100 once rated
    /// endurance is exceeded), or null when the drive does not report it or the process lacks
    /// rights (reliability counters typically require elevation).
    /// </summary>
    private static int? TryReadWear(ManagementObject disk)
    {
        try
        {
            using var related = disk.GetRelated("MSFT_StorageReliabilityCounter");
            foreach (ManagementBaseObject rc in related)
            {
                using (rc)
                {
                    var w = rc["Wear"];
                    if (w is null) continue;
                    int val = Convert.ToInt32(w);
                    if (val is >= 0 and <= 255) return val;
                }
            }
        }
        catch
        {
            // Unsupported drive or access denied - wear stays unknown.
        }
        return null;
    }

    private static ushort ToUInt16(object? v) => v is null ? (ushort)0 : Convert.ToUInt16(v);
    private static ulong ToUInt64(object? v) => v is null ? 0ul : Convert.ToUInt64(v);
}
