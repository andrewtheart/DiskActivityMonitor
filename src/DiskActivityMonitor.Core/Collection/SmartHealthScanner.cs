using System.Globalization;
using System.Management;
using DiskActivityMonitor.Core.Models;

namespace DiskActivityMonitor.Core.Collection;

public enum SmartScanGrade
{
    Healthy,
    Attention,
    Critical,
    Limited,
    Unavailable,
}

/// <summary>Read-only, point-in-time drive health report used by the tray's live SMART scan UI.</summary>
public sealed class SmartHealthScanResult
{
    public required string DiskId { get; init; }
    public required string DevicePath { get; init; }
    public required string DisplayName { get; init; }
    public string Model { get; init; } = "";
    public string SerialNumber { get; init; } = "";
    public string FirmwareVersion { get; init; } = "";
    public string BusType { get; init; } = CoreText.T("Smart_BusUnknown");
    public string WindowsHealth { get; init; } = CoreText.T("Smart_Unknown");
    public string OperationalStatus { get; init; } = CoreText.T("Smart_Unknown");
    public string DeviceStatus { get; init; } = CoreText.T("Smart_Unknown");
    public string SmartAccess { get; init; } = CoreText.T("Smart_AccessNotAvailable");
    public DateTime ScannedUtc { get; init; }
    public bool DiskPresent { get; init; }
    public bool SmartTelemetryAvailable { get; init; }
    public int ControllerErrorCount { get; init; }
    public int? TemperatureC { get; init; }
    public int? TemperatureMaxC { get; init; }
    public int? WearPercent { get; init; }
    public int? AvailableSparePercent { get; init; }
    public int? CriticalWarning { get; init; }
    public long? PowerOnHours { get; init; }
    public long? UnsafeShutdowns { get; init; }
    public long? MediaErrors { get; init; }
    public long? ReadErrorsTotal { get; init; }
    public long? ReadErrorsUncorrected { get; init; }
    public long? WriteErrorsTotal { get; init; }
    public long? WriteErrorsUncorrected { get; init; }
    public long? LifetimeBytesWritten { get; init; }
    public long? LifetimeBytesRead { get; init; }
    public SmartScanGrade Grade { get; init; }
    public required string Headline { get; init; }
    public required string Summary { get; init; }
    public IReadOnlyList<string> Findings { get; init; } = [];
}

/// <summary>
/// Performs a safe, read-only health scan using MSFT_PhysicalDisk, its reliability counters,
/// Win32_DiskDrive, and the direct NVMe SMART/Health log. It deliberately never sends an ATA/NVMe
/// self-test command and never enables ATA pass-through for USB/removable disks. Windows-reported
/// values and direct SMART telemetry are kept apart, and a value no source reported stays
/// "Not reported" rather than being assumed healthy.
/// </summary>
public static class SmartHealthScanner
{
    /// <summary>
    /// What the probe found. <paramref name="HealthStatus"/> and <paramref name="OperationalStatus"/>
    /// are the raw MSFT_PhysicalDisk codes, null/empty when Windows did not report them, and
    /// <paramref name="DeviceStatus"/> is the Win32_DiskDrive status text. <paramref name="ReliabilityAvailable"/>
    /// means Windows returned reliability error counters; <paramref name="ReliabilityQueried"/> means
    /// the scan asked for them at all (only an elevated process can read them).
    /// </summary>
    public sealed record Evidence(
        DiskInfo? DetectedDisk = null,
        SmartLifetimeReader.SmartLifetime? Direct = null,
        ushort? HealthStatus = null,
        IReadOnlyList<ushort>? OperationalStatus = null,
        string DeviceStatus = NotReported,
        string BusType = "Unknown",
        string FirmwareVersion = "",
        int? TemperatureMaxC = null,
        long? ReadErrorsTotal = null,
        long? ReadErrorsUncorrected = null,
        long? WriteErrorsTotal = null,
        long? WriteErrorsUncorrected = null,
        bool ReliabilityAvailable = false,
        IReadOnlyList<string>? OperationalDetails = null,
        bool ReliabilityQueried = false);

    /// <summary>MSFT_PhysicalDisk values for one disk, as Windows Storage reported them.</summary>
    internal sealed record WindowsStorageDisk(
        string FriendlyName,
        string SerialNumber,
        string FirmwareVersion,
        ushort? BusType,
        ushort? HealthStatus,
        IReadOnlyList<ushort> OperationalStatus,
        IReadOnlyList<string> OperationalDetails,
        WindowsReliability? Reliability,
        bool ReliabilityQueried = false);

    /// <summary>
    /// MSFT_StorageReliabilityCounter values; null fields were not reported. TemperatureMaxC is the
    /// highest temperature at which the drive is rated for normal operation, a limit rather than a reading.
    /// </summary>
    internal sealed record WindowsReliability(
        int? TemperatureMaxC,
        long? ReadErrorsTotal,
        long? ReadErrorsUncorrected,
        long? WriteErrorsTotal,
        long? WriteErrorsUncorrected)
    {
        /// <summary>True when Windows reported at least one error counter, i.e. an actual measurement.</summary>
        public bool HasErrorCounters =>
            ReadErrorsTotal is not null || ReadErrorsUncorrected is not null ||
            WriteErrorsTotal is not null || WriteErrorsUncorrected is not null;
    }

    /// <summary>Win32_DiskDrive identity and status for one disk.</summary>
    internal sealed record Win32Disk(string Model, string SerialNumber, string FirmwareRevision, string Status);

    private const string NotReported = "Not reported";

    // NVMe SMART/Health Critical Warning bit 1: a temperature is past an over- or under-temperature
    // threshold. That is an operating condition the drive recovers from, unlike every other bit.
    private const int NvmeTemperatureWarning = 0x02;

    // MSFT_PhysicalDisk OperationalStatus codes, from the Storage provider's ValueMap.
    private static readonly ushort[] CriticalOperationalStatuses =
        [5, 6, 7, 13, 16, 0xD004 /* Failed media */, 0xD007 /* IO error */, 0xD018 /* Device hardware error */, 0xD019 /* Not usable */];
    private static readonly ushort[] AttentionOperationalStatuses =
        [3, 4, 12, 14 /* Aborted: an unexpected stop */, 0xD005 /* Split */, 0xD006 /* Stale metadata */, 0xD008 /* Unrecognized metadata */,
         0xD01A /* Transient error */, 0xD025 /* Threshold exceeded */, 0xD026 /* Abnormal latency */];

    // How long each Windows query waits for its results. The Storage provider can take tens of
    // seconds, or stall, for some disks (notably USB bridges). It does not bound connecting to WMI or
    // the direct NVMe read.
    private static readonly TimeSpan WmiQueryTimeout = TimeSpan.FromSeconds(10);

    // Reliability counters are only returned to elevated callers; an unelevated query just waits
    // for nothing, so the scan skips it.
    private static readonly Lazy<bool> IsElevated = new(() =>
    {
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        return new System.Security.Principal.WindowsPrincipal(identity)
            .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    });

    public static SmartHealthScanResult Scan(
        DiskInfo disk,
        int controllerErrorCount = 0,
        IProgress<string>? progress = null,
        Func<DiskInfo, Evidence>? probe = null,
        TimeProvider? timeProvider = null)
    {
        progress?.Report(CoreText.T("Smart_ProgressLocating"));
        Evidence evidence;
        try
        {
            evidence = (probe ?? ProbeWindows)(disk);
        }
        catch
        {
            evidence = new Evidence();
        }
        progress?.Report(CoreText.T("Smart_ProgressDeviceStatus"));
        progress?.Report(CoreText.T("Smart_ProgressNvmeTelemetry"));
        var result = Assess(disk, controllerErrorCount, evidence, (timeProvider ?? TimeProvider.System).GetUtcNow().UtcDateTime);
        progress?.Report(CoreText.T("Smart_ProgressPreparingReport"));
        return result;
    }

    public static SmartHealthScanResult Assess(DiskInfo disk, int controllerErrorCount, Evidence evidence, DateTime scannedUtc)
    {
        bool present = evidence.DetectedDisk is not null;
        var direct = evidence.Direct;
        bool directAvailable = direct is not null;
        bool smartAvailable = evidence.ReliabilityAvailable || directAvailable;
        var detected = evidence.DetectedDisk ?? disk;
        var operationalCodes = evidence.OperationalStatus ?? [];
        string health = DescribeHealthStatus(evidence.HealthStatus);
        string operational = DescribeOperationalStatus(operationalCodes);
        var grade = DetermineGrade(present, smartAvailable, evidence.HealthStatus, operationalCodes,
            evidence.DeviceStatus, direct?.CriticalWarning, direct?.MediaErrors, evidence.ReadErrorsUncorrected,
            evidence.WriteErrorsUncorrected, controllerErrorCount);
        string smartAccess = directAvailable && evidence.ReliabilityAvailable ? CoreText.T("Smart_AccessDirectAndWindows")
            : directAvailable ? CoreText.T("Smart_AccessDirectNvme")
            : evidence.ReliabilityAvailable ? CoreText.T("Smart_AccessWindowsCounters")
            : evidence.BusType == "USB" && evidence.ReliabilityQueried ? CoreText.T("Smart_AccessNotExposedUsb") : CoreText.T("Smart_AccessNotExposedProcess");
        // The device status and bus type stay in their reported (English) form for the checks above;
        // only the text shown in the report is translated.
        string deviceStatus = evidence.DeviceStatus == NotReported ? CoreText.T("Smart_NotReported") : evidence.DeviceStatus;
        var (headline, summary) = BuildSummary(grade, evidence.HealthStatus, health, operational,
            deviceStatus, WindowsReportsAttention(evidence.HealthStatus, operationalCodes, evidence.DeviceStatus),
            (direct?.CriticalWarning & NvmeTemperatureWarning) > 0, controllerErrorCount, evidence.BusType);
        var findings = BuildFindings(present, health, operational, evidence.OperationalDetails ?? [],
            deviceStatus, evidence.BusType, smartAvailable, evidence.ReliabilityQueried, controllerErrorCount,
            direct?.TemperatureC, direct?.PercentUsed, direct?.AvailableSparePercent,
            direct?.CriticalWarning, direct?.MediaErrors, evidence.ReliabilityAvailable,
            evidence.ReadErrorsTotal, evidence.ReadErrorsUncorrected,
            evidence.WriteErrorsTotal, evidence.WriteErrorsUncorrected);
        return new SmartHealthScanResult
        {
            DiskId = disk.DiskId, DevicePath = DevicePathOf(disk), DisplayName = disk.DisplayName,
            Model = detected.FriendlyName, SerialNumber = detected.SerialNumber.Trim(), FirmwareVersion = evidence.FirmwareVersion.Trim(),
            BusType = DisplayBusType(evidence.BusType), WindowsHealth = health, OperationalStatus = operational,
            DeviceStatus = deviceStatus, SmartAccess = smartAccess, ScannedUtc = scannedUtc,
            DiskPresent = present, SmartTelemetryAvailable = smartAvailable, ControllerErrorCount = Math.Max(0, controllerErrorCount),
            TemperatureC = direct?.TemperatureC, TemperatureMaxC = evidence.TemperatureMaxC, WearPercent = direct?.PercentUsed,
            AvailableSparePercent = direct?.AvailableSparePercent, CriticalWarning = direct?.CriticalWarning,
            PowerOnHours = direct?.PowerOnHours, UnsafeShutdowns = direct?.UnsafeShutdowns, MediaErrors = direct?.MediaErrors,
            ReadErrorsTotal = evidence.ReadErrorsTotal, ReadErrorsUncorrected = evidence.ReadErrorsUncorrected,
            WriteErrorsTotal = evidence.WriteErrorsTotal, WriteErrorsUncorrected = evidence.WriteErrorsUncorrected,
            LifetimeBytesWritten = direct is { BytesWritten: > 0 } written ? written.BytesWritten : null,
            LifetimeBytesRead = direct is { BytesRead: > 0 } read ? read.BytesRead : null,
            Grade = grade, Headline = headline, Summary = summary, Findings = findings,
        };
    }

    /// <summary>The disk's device path, or "Not attached" when no Windows disk number is known for it.</summary>
    public static string DevicePathOf(DiskInfo disk)
        => disk.DeviceNumber is int number ? $@"\\.\PhysicalDrive{number}" : CoreText.T("Smart_NotAttached");

    private static Evidence ProbeWindows(DiskInfo disk)
    {
        // Only the current disk number reaches this drive: a stored id can be a number Windows has
        // since given to another drive.
        if (disk.DeviceNumber is not int number || number < 0)
            return new Evidence();
        return BuildEvidence(
            disk,
            TryQueryStorageDisk(number),
            TryQueryWin32Disk(number),
            SmartLifetimeReader.Read(number, allowAtaPassthrough: false));
    }

    /// <summary>
    /// Combines what each source reported for one disk. The disk counts as present only when at
    /// least one source located it, and a source that failed or did not answer contributes nothing.
    /// </summary>
    internal static Evidence BuildEvidence(
        DiskInfo disk,
        WindowsStorageDisk? storage,
        Win32Disk? win32,
        SmartLifetimeReader.SmartLifetime? direct)
    {
        if (storage is null && win32 is null && direct is null)
            return new Evidence();

        // Identity comes from live sources only: the repository's record for this disk number may
        // describe a drive that has since been replaced.
        var detected = new DiskInfo
        {
            DiskId = disk.DiskId,
            InstanceName = disk.InstanceName,
            DeviceNumber = disk.DeviceNumber,
            Volumes = disk.Volumes,
            MediaType = disk.MediaType,
            FriendlyName = FirstNonBlank(storage?.FriendlyName, win32?.Model),
            SerialNumber = FirstNonBlank(storage?.SerialNumber, win32?.SerialNumber),
        };
        var reliability = storage?.Reliability;
        return new Evidence(
            detected,
            direct,
            storage?.HealthStatus,
            storage?.OperationalStatus,
            FirstNonBlank(win32?.Status, NotReported),
            storage?.BusType is ushort bus ? DescribeBusType(bus) : direct is not null ? "NVMe" : "Unknown",
            FirstNonBlank(storage?.FirmwareVersion, win32?.FirmwareRevision),
            reliability?.TemperatureMaxC,
            reliability?.ReadErrorsTotal,
            reliability?.ReadErrorsUncorrected,
            reliability?.WriteErrorsTotal,
            reliability?.WriteErrorsUncorrected,
            // A rated temperature limit alone is not evidence of health; error counters are.
            reliability?.HasErrorCounters == true,
            storage?.OperationalDetails,
            storage?.ReliabilityQueried == true);
    }

    private static WindowsStorageDisk? TryQueryStorageDisk(int number)
    {
        try
        {
            var scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
            using var item = FindPhysicalDisk(scope, number);
            if (item is null)
                return null;

            bool queryReliability = IsElevated.Value;
            return new WindowsStorageDisk(
                Text(Property(item, "FriendlyName")),
                Text(Property(item, "SerialNumber")),
                Text(Property(item, "FirmwareVersion")),
                Property(item, "BusType") is { } bus ? Convert.ToUInt16(bus, CultureInfo.InvariantCulture) : null,
                Property(item, "HealthStatus") is { } health ? Convert.ToUInt16(health, CultureInfo.InvariantCulture) : null,
                Property(item, "OperationalStatus") is ushort[] statuses ? statuses : [],
                Property(item, "OperationalDetails") is string[] details
                    ? details.Where(detail => !string.IsNullOrWhiteSpace(detail)).Select(detail => detail.Trim()).ToArray()
                    : [],
                queryReliability ? TryQueryReliability(item) : null,
                queryReliability);
        }
        catch
        {
            // Storage provider unavailable, access denied or timed out: Windows health stays unreported.
        }
        return null;
    }

    /// <summary>
    /// Finds the MSFT_PhysicalDisk that is local disk <paramref name="number"/> (\\.\PhysicalDriveN).
    /// MSFT_PhysicalDisk.DeviceId only names the disk within its storage subsystem; the disk number is
    /// MSFT_StorageNodeToPhysicalDisk.DiskNumber, which is scoped to the association's storage node, so
    /// only associations of this computer's node count. Returns null when that cannot be established
    /// or when no disk or more than one disk matches, so Windows health is never attributed to another drive.
    /// </summary>
    private static ManagementObject? FindPhysicalDisk(ManagementScope scope, int number)
    {
        string? match = SelectLocalDiskPath(ReadLocalDiskAssociations(scope), number);
        if (match is null)
            return null;

        // Fetch it through a bounded enumeration: ManagementObject.Get() does not honour a timeout.
        using var diskSearcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM MSFT_PhysicalDisk"), BoundedEnumeration());
        using var disks = diskSearcher.Get();
        ManagementObject? found = null;
        foreach (ManagementObject candidate in disks)
        {
            if (found is null && string.Equals(candidate.Path.RelativePath, match, StringComparison.OrdinalIgnoreCase))
                found = candidate;
            else
                candidate.Dispose();
        }
        return found;
    }

    /// <summary>
    /// Reads (node-local disk number, MSFT_PhysicalDisk relative path) pairs from the
    /// MSFT_StorageNodeToPhysicalDisk associations of this computer's storage nodes.
    /// </summary>
    internal static List<(long DiskNumber, string PhysicalDisk)> ReadLocalDiskAssociations(ManagementScope scope)
    {
        var localNodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var nodeSearcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM MSFT_StorageNode"), BoundedEnumeration()))
        using (var nodes = nodeSearcher.Get())
        {
            foreach (ManagementObject node in nodes)
            {
                using (node)
                {
                    if (IsThisComputer(Text(Property(node, "Name"))))
                        localNodes.Add(node.Path.RelativePath);
                }
            }
        }

        // The provider rejects a WHERE clause on this association, so filter here.
        var associations = new List<(long DiskNumber, string PhysicalDisk)>();
        using (var searcher = new ManagementObjectSearcher(
                   scope, new ObjectQuery("SELECT * FROM MSFT_StorageNodeToPhysicalDisk"), BoundedEnumeration()))
        using (var links = searcher.Get())
        {
            foreach (ManagementBaseObject link in links)
            {
                using (link)
                {
                    if (Property(link, "DiskNumber") is { } diskNumber
                        && Property(link, "PhysicalDisk") is string disk
                        && Property(link, "StorageNode") is string node
                        && localNodes.Contains(new ManagementPath(node).RelativePath))
                        associations.Add((Convert.ToInt64(diskNumber, CultureInfo.InvariantCulture), new ManagementPath(disk).RelativePath));
                }
            }
        }
        return associations;
    }

    /// <summary>True when a storage node name is this computer's NetBIOS name, DNS host name or a fully qualified form of either.</summary>
    private static bool IsThisComputer(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;
        foreach (string local in new[] { Environment.MachineName, System.Net.Dns.GetHostName() })
        {
            if (string.Equals(name, local, StringComparison.OrdinalIgnoreCase)
                || name.StartsWith(local + ".", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Picks the physical disk whose node-local number is <paramref name="number"/>. Several paths to
    /// one disk (MPIO) count once; zero or several different disks, or a disk that is also associated
    /// with another number, give null rather than a guess.
    /// </summary>
    internal static string? SelectLocalDiskPath(IReadOnlyList<(long DiskNumber, string PhysicalDisk)> associations, int number)
        => ValidatedLocalDisks(associations).TryGetValue(number, out string? path) ? path : null;

    /// <summary>
    /// The local disk numbers that name exactly one physical disk, where that disk is associated with
    /// no other number, checked across every association rather than only the numbers asked about.
    /// </summary>
    internal static Dictionary<int, string> ValidatedLocalDisks(IReadOnlyList<(long DiskNumber, string PhysicalDisk)> associations)
    {
        var numbersByDisk = associations
            .GroupBy(association => association.PhysicalDisk, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Select(association => association.DiskNumber).Distinct().Count(), StringComparer.OrdinalIgnoreCase);
        var result = new Dictionary<int, string>();
        foreach (var group in associations.GroupBy(association => association.DiskNumber))
        {
            var disks = group.Select(association => association.PhysicalDisk).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (disks.Count == 1 && numbersByDisk[disks[0]] == 1 && group.Key is >= 0 and <= int.MaxValue)
                result[(int)group.Key] = disks[0];
        }
        return result;
    }

    private static WindowsReliability? TryQueryReliability(ManagementObject physicalDisk)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                physicalDisk.Scope,
                new RelatedObjectQuery(physicalDisk.Path.RelativePath, "MSFT_StorageReliabilityCounter"),
                BoundedEnumeration());
            using var counters = searcher.Get();
            foreach (ManagementBaseObject counter in counters)
            {
                using (counter)
                {
                    var reliability = new WindowsReliability(
                        Celsius(Property(counter, "TemperatureMax")),
                        Count(Property(counter, "ReadErrorsTotal")),
                        Count(Property(counter, "ReadErrorsUncorrected")),
                        Count(Property(counter, "WriteErrorsTotal")),
                        Count(Property(counter, "WriteErrorsUncorrected")));
                    return reliability == new WindowsReliability(null, null, null, null, null) ? null : reliability;
                }
            }
        }
        catch
        {
            // Reliability counters usually need elevation, and some bridges never answer.
        }
        return null;
    }

    private static Win32Disk? TryQueryWin32Disk(int number)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                new ManagementScope(@"\\.\root\cimv2"),
                new ObjectQuery(
                    "SELECT Index, Model, SerialNumber, FirmwareRevision, Status FROM Win32_DiskDrive " +
                    $"WHERE Index = {number.ToString(CultureInfo.InvariantCulture)}"),
                BoundedEnumeration());
            using var drives = searcher.Get();
            foreach (ManagementBaseObject drive in drives)
            {
                using (drive)
                {
                    return new Win32Disk(
                        Text(Property(drive, "Model")),
                        Text(Property(drive, "SerialNumber")),
                        Text(Property(drive, "FirmwareRevision")),
                        Text(Property(drive, "Status")));
                }
            }
        }
        catch
        {
            // WMI unavailable or timed out: the device status stays unreported.
        }
        return null;
    }

    internal static System.Management.EnumerationOptions BoundedEnumeration()
        => new() { Timeout = WmiQueryTimeout, ReturnImmediately = true, Rewindable = false };

    private static string Text(object? value) => value?.ToString()?.Trim() ?? "";

    private static object? Property(ManagementBaseObject item, string name)
    {
        try
        {
            return item[name];
        }
        catch (ManagementException)
        {
            return null; // the class has no such property on this Windows build
        }
    }

    // Drives that do not report a temperature leave the counter at 0.
    private static int? Celsius(object? value)
        => value is not null && Convert.ToInt32(value, CultureInfo.InvariantCulture) is int celsius and > 0 ? celsius : null;

    private static long? Count(object? value)
    {
        if (value is null)
            return null;
        ulong count = Convert.ToUInt64(value, CultureInfo.InvariantCulture);
        return count > long.MaxValue ? long.MaxValue : (long)count;
    }

    private static string FirstNonBlank(params string?[] values)
        => values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim() ?? "";

    public static SmartScanGrade DetermineGrade(
        bool diskPresent,
        bool smartTelemetryAvailable,
        ushort? healthStatus,
        IReadOnlyCollection<ushort>? operationalStatuses,
        string? win32Status,
        int? criticalWarning,
        long? mediaErrors,
        long? readErrorsUncorrected,
        long? writeErrorsUncorrected,
        int controllerErrorCount)
    {
        if (!diskPresent) return SmartScanGrade.Unavailable;

        var operational = operationalStatuses ?? [];
        bool critical = healthStatus == 2 ||
                        operational.Any(CriticalOperationalStatuses.Contains) ||
                        Win32StatusIs(win32Status, "Error", "Pred Fail", "NonRecover", "Lost Comm") ||
                        (criticalWarning & ~NvmeTemperatureWarning) > 0 || mediaErrors > 0 ||
                        readErrorsUncorrected > 0 || writeErrorsUncorrected > 0;
        if (critical) return SmartScanGrade.Critical;

        bool attention = WindowsReportsAttention(healthStatus, operational, win32Status) ||
                         (criticalWarning & NvmeTemperatureWarning) > 0 ||
                         controllerErrorCount > 0;
        if (attention) return SmartScanGrade.Attention;

        return smartTelemetryAvailable ? SmartScanGrade.Healthy : SmartScanGrade.Limited;
    }

    private static bool WindowsReportsAttention(ushort? healthStatus, IReadOnlyCollection<ushort> operational, string? win32Status)
        => healthStatus == 1 || operational.Any(AttentionOperationalStatuses.Contains) ||
           Win32StatusIs(win32Status, "Degraded", "Stressed", "No Contact");

    private static bool Win32StatusIs(string? status, params string[] values)
        => values.Any(value => string.Equals(status?.Trim(), value, StringComparison.OrdinalIgnoreCase));

    /// <summary>Names each flag set in an NVMe SMART/Health Critical Warning byte.</summary>
    public static string DescribeNvmeCriticalWarning(int warning)
    {
        var flags = new List<string>();
        if ((warning & 0x01) != 0) flags.Add(CoreText.T("Smart_NvmeWarningSpare"));
        if ((warning & NvmeTemperatureWarning) != 0) flags.Add(CoreText.T("Smart_NvmeWarningTemperature"));
        if ((warning & 0x04) != 0) flags.Add(CoreText.T("Smart_NvmeWarningReliability"));
        if ((warning & 0x08) != 0) flags.Add(CoreText.T("Smart_NvmeWarningReadOnly"));
        if ((warning & 0x10) != 0) flags.Add(CoreText.T("Smart_NvmeWarningBackupFailed"));
        if ((warning & 0x20) != 0) flags.Add(CoreText.T("Smart_NvmeWarningPersistentMemory"));
        if ((warning & ~0x3F) != 0) flags.Add(CoreText.T("Smart_NvmeWarningReservedBits"));
        return flags.Count == 0 ? CoreText.T("Smart_NvmeWarningNone") : string.Join("; ", flags);
    }

    public static string DescribeHealthStatus(ushort? status) => status switch
    {
        0 => CoreText.T("Smart_HealthHealthy"),
        1 => CoreText.T("Smart_HealthWarning"),
        2 => CoreText.T("Smart_HealthUnhealthy"),
        5 => CoreText.T("Smart_Unknown"),
        null => CoreText.T("Smart_NotReported"),
        _ => CoreText.F("Smart_StatusCode", status),
    };

    /// <summary>
    /// Names a MSFT_PhysicalDisk bus type. The name stays in English because the scan compares it
    /// (for example with "USB"); the report shows it through <see cref="DisplayBusType"/>.
    /// </summary>
    public static string DescribeBusType(ushort? busType) => busType switch
    {
        1 => "SCSI", 2 => "ATAPI", 3 => "ATA", 4 => "IEEE 1394", 6 => "Fibre Channel",
        7 => "USB", 8 => "RAID", 9 => "iSCSI", 10 => "SAS", 11 => "SATA", 12 => "SD",
        13 => "MMC", 14 => "Virtual", 15 => "File-backed virtual", 16 => "Storage Spaces",
        17 => "NVMe", 18 => "Storage-class memory", 19 => "UFS", 0 or null => "Unknown", _ => $"Bus {busType}",
    };

    /// <summary>A bus type named by <see cref="DescribeBusType"/>, in the user's language.</summary>
    private static string DisplayBusType(string busType) => busType switch
    {
        "Unknown" => CoreText.T("Smart_BusUnknown"),
        "Virtual" => CoreText.T("Smart_BusVirtual"),
        "File-backed virtual" => CoreText.T("Smart_BusFileBackedVirtual"),
        "Storage Spaces" => CoreText.T("Smart_BusStorageSpaces"),
        "Storage-class memory" => CoreText.T("Smart_BusStorageClassMemory"),
        _ when busType.StartsWith("Bus ", StringComparison.Ordinal) => CoreText.F("Smart_BusCode", busType[4..]),
        _ => busType,
    };

    public static string DescribeOperationalStatus(IEnumerable<ushort> statuses)
    {
        var text = statuses.Select(s => s switch
        {
            0 => CoreText.T("Smart_Unknown"), 1 => CoreText.T("Smart_OpOther"), 2 => CoreText.T("Smart_OpOk"),
            3 => CoreText.T("Smart_OpDegraded"), 4 => CoreText.T("Smart_OpStressed"),
            5 => CoreText.T("Smart_OpPredictiveFailure"), 6 => CoreText.T("Smart_OpError"),
            7 => CoreText.T("Smart_OpNonRecoverableError"), 8 => CoreText.T("Smart_OpStarting"),
            9 => CoreText.T("Smart_OpStopping"), 10 => CoreText.T("Smart_OpStopped"), 11 => CoreText.T("Smart_OpInService"),
            12 => CoreText.T("Smart_OpNoContact"), 13 => CoreText.T("Smart_OpLostCommunication"),
            14 => CoreText.T("Smart_OpAborted"), 15 => CoreText.T("Smart_OpDormant"),
            16 => CoreText.T("Smart_OpSupportingEntityInError"), 17 => CoreText.T("Smart_OpCompleted"),
            18 => CoreText.T("Smart_OpPowerMode"), 19 => CoreText.T("Smart_OpRelocating"),
            0xD004 => CoreText.T("Smart_OpFailedMedia"), 0xD005 => CoreText.T("Smart_OpSplit"),
            0xD006 => CoreText.T("Smart_OpStaleMetadata"), 0xD007 => CoreText.T("Smart_OpIoError"),
            0xD008 => CoreText.T("Smart_OpUnrecognizedMetadata"), 0xD015 => CoreText.T("Smart_OpRemovingFromPool"),
            0xD016 => CoreText.T("Smart_OpInMaintenanceMode"), 0xD017 => CoreText.T("Smart_OpUpdatingFirmware"),
            0xD018 => CoreText.T("Smart_OpDeviceHardwareError"), 0xD019 => CoreText.T("Smart_OpNotUsable"),
            0xD01A => CoreText.T("Smart_OpTransientError"), 0xD01C => CoreText.T("Smart_OpStartingMaintenanceMode"),
            0xD01D => CoreText.T("Smart_OpStoppingMaintenanceMode"),
            0xD025 => CoreText.T("Smart_OpThresholdExceeded"), 0xD026 => CoreText.T("Smart_OpAbnormalLatency"),
            _ => CoreText.F("Smart_StatusCode", s),
        }).Distinct().ToList();
        return text.Count == 0 ? CoreText.T("Smart_NotReported") : string.Join(", ", text);
    }

    private static (string Headline, string Summary) BuildSummary(
        SmartScanGrade grade,
        ushort? healthStatus,
        string health,
        string operational,
        string deviceStatus,
        bool windowsAttention,
        bool temperatureWarning,
        int controllerErrorCount,
        string busType)
    {
        string alsoErrors = controllerErrorCount <= 0 ? ""
            : " " + (controllerErrorCount == 1
                ? CoreText.F("Smart_AlsoRecordsErrorsOne", controllerErrorCount)
                : CoreText.F("Smart_AlsoRecordsErrorsMany", controllerErrorCount));
        return grade switch
        {
            SmartScanGrade.Critical => (
                CoreText.T("Smart_HeadlineCritical"),
                CoreText.F("Smart_SummaryCritical", health, operational)),
            SmartScanGrade.Attention when windowsAttention => (
                CoreText.T("Smart_HeadlineWindowsWarning"),
                CoreText.F("Smart_SummaryWindowsWarning", health, operational, deviceStatus) + alsoErrors),
            SmartScanGrade.Attention when temperatureWarning => (
                CoreText.T("Smart_HeadlineTemperature"),
                CoreText.T("Smart_SummaryTemperature") + alsoErrors),
            SmartScanGrade.Attention => (
                CoreText.T("Smart_HeadlineConnection"),
                healthStatus is null
                    ? controllerErrorCount == 1
                        ? CoreText.F("Smart_SummaryConnectionNoHealthOne", controllerErrorCount)
                        : CoreText.F("Smart_SummaryConnectionNoHealthMany", controllerErrorCount)
                    : controllerErrorCount == 1
                        ? CoreText.F("Smart_SummaryConnectionOne", health, controllerErrorCount)
                        : CoreText.F("Smart_SummaryConnectionMany", health, controllerErrorCount)),
            SmartScanGrade.Healthy => (
                CoreText.T("Smart_HeadlineHealthy"),
                healthStatus switch
                {
                    0 => CoreText.T("Smart_SummaryHealthy"),
                    null => CoreText.T("Smart_SummaryHealthyNoWindowsHealth"),
                    _ => CoreText.F("Smart_SummaryHealthyWindowsHealth", health),
                }),
            SmartScanGrade.Limited => (
                healthStatus == 0 ? CoreText.T("Smart_HeadlineLimitedWindowsHealthy") : CoreText.T("Smart_HeadlineLimited"),
                (healthStatus is null, busType == "Unknown") switch
                {
                    (true, true) => CoreText.T("Smart_SummaryLimitedNoHealth"),
                    (true, false) => CoreText.F("Smart_SummaryLimitedNoHealthBus", DisplayBusType(busType)),
                    (false, true) => CoreText.F("Smart_SummaryLimited", health),
                    (false, false) => CoreText.F("Smart_SummaryLimitedBus", health, DisplayBusType(busType)),
                }),
            _ => (CoreText.T("Smart_HeadlineUnavailable"), CoreText.T("Smart_SummaryUnavailable")),
        };
    }

    private static IReadOnlyList<string> BuildFindings(
        bool present,
        string health,
        string operational,
        IReadOnlyList<string> operationalDetails,
        string win32Status,
        string busType,
        bool smartAvailable,
        bool reliabilityQueried,
        int controllerErrorCount,
        int? temperature,
        int? wear,
        int? spare,
        int? criticalWarning,
        long? mediaErrors,
        bool reliabilityAvailable,
        long? readErrorsTotal,
        long? readErrorsUncorrected,
        long? writeErrorsTotal,
        long? writeErrorsUncorrected)
    {
        var findings = new List<string>();
        if (!present) return findings;

        findings.Add(CoreText.F("Smart_FindingWindowsHealth", health, operational, win32Status));
        if (operationalDetails.Count > 0)
            findings.Add(CoreText.F("Smart_FindingOperationalDetails", string.Join(", ", operationalDetails)));
        if (controllerErrorCount > 0)
            findings.Add(controllerErrorCount == 1
                ? CoreText.F("Smart_FindingControllerErrorsOne", controllerErrorCount)
                : CoreText.F("Smart_FindingControllerErrorsMany", controllerErrorCount));
        if (!smartAvailable)
        {
            findings.Add(busType == "USB" && reliabilityQueried
                ? CoreText.T("Smart_FindingUsbBridgeNoSmart")
                : reliabilityQueried
                    ? CoreText.T("Smart_FindingSmartUnavailable")
                    : CoreText.T("Smart_FindingSmartUnavailableToScan"));
        }
        if (temperature is int temp) findings.Add(CoreText.F("Smart_FindingTemperature", temp));
        if (wear is int wearValue) findings.Add(CoreText.F("Smart_FindingEnduranceUsed", wearValue));
        if (spare is int spareValue) findings.Add(CoreText.F("Smart_FindingAvailableSpare", spareValue));
        // Measured zeroes are shown too, so a clean direct reading stays visible next to a Windows warning.
        if (criticalWarning is int warning)
            findings.Add(CoreText.F("Smart_FindingCriticalWarning", warning, DescribeNvmeCriticalWarning(warning)));
        if (mediaErrors is long media)
            findings.Add(CoreText.F("Smart_FindingMediaErrors", media));
        if (reliabilityAvailable || readErrorsUncorrected > 0 || writeErrorsUncorrected > 0)
            findings.Add(CoreText.F("Smart_FindingReliabilityCounters",
                Reported(readErrorsTotal), Reported(readErrorsUncorrected), Reported(writeErrorsTotal), Reported(writeErrorsUncorrected)));
        if (controllerErrorCount > 0)
            findings.Add(CoreText.T("Smart_FindingRecommendedConnection"));
        return findings;

        static string Reported(long? count) => count is long value ? value.ToString("N0", CultureInfo.CurrentCulture) : CoreText.T("Smart_CountNotReported");
    }
}