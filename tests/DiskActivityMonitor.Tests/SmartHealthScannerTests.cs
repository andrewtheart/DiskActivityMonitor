using DiskActivityMonitor.Core.Collection;
using DiskActivityMonitor.Core.Models;

namespace DiskActivityMonitor.Tests;

public class SmartHealthScannerTests
{
    private static readonly DateTime ScanTime = new(2026, 7, 28, 12, 34, 56, DateTimeKind.Utc);

    private static DiskInfo Disk(string id = "2") => new()
    {
        DiskId = id, InstanceName = $"{id} F:", FriendlyName = "Original model",
        SerialNumber = "ORIGINAL", Volumes = "F:", MediaType = DiskMediaType.Ssd,
    };

    private static DiskInfo Detected() => new()
    {
        DiskId = "2", InstanceName = "2 F:", FriendlyName = "Detected model",
        SerialNumber = " SERIAL ", Volumes = "F:", MediaType = DiskMediaType.Ssd,
    };

    [Fact]
    public void Scan_ProbeSuccess_ReportsProgressAndUsesInjectedClock()
    {
        var progress = new RecordingProgress();
        var result = SmartHealthScanner.Scan(Disk(), 4, progress, _ => CompleteEvidence(), new FixedTimeProvider(ScanTime));

        Assert.Equal([
            "Locating the physical disk in Windows Storage...",
            "Checking device status and firmware...",
            "Requesting direct NVMe SMART/Health telemetry...",
            "Preparing the health report...",
        ], progress.Messages);
        AssertCompleteResult(result);
    }

    [Fact]
    public void Scan_ProbeThrows_ReturnsUnavailableWithoutProgress()
    {
        var result = SmartHealthScanner.Scan(Disk("bad"), -2, probe: _ => throw new InvalidOperationException());
        Assert.Equal(SmartScanGrade.Unavailable, result.Grade);
        Assert.False(result.DiskPresent);
        Assert.Equal(0, result.ControllerErrorCount);
        Assert.Equal("Physical disk not available", result.Headline);
        Assert.Empty(result.Findings);
    }

    [Fact]
    public void Scan_DefaultProbe_ReportsWhatWindowsStorageReports()
    {
        ushort? health = null;
        ushort[] operational = [];
        ushort? bus = null;
        using (var searcher = new System.Management.ManagementObjectSearcher(
                   @"root\Microsoft\Windows\Storage",
                   "SELECT HealthStatus, OperationalStatus, BusType FROM MSFT_PhysicalDisk WHERE DeviceId = '0'"))
        using (var disks = searcher.Get())
        {
            foreach (var disk in disks)
            {
                using (disk)
                {
                    health = (ushort)disk["HealthStatus"];
                    operational = (ushort[])disk["OperationalStatus"];
                    bus = (ushort)disk["BusType"];
                }
            }
        }

        var live = SmartHealthScanner.Scan(Disk("0"));
        var invalid = SmartHealthScanner.Scan(Disk("not-a-number"));

        Assert.Equal("0", live.DiskId);
        Assert.Equal(SmartHealthScanner.DescribeHealthStatus(health), live.WindowsHealth);
        Assert.Equal(SmartHealthScanner.DescribeOperationalStatus(operational), live.OperationalStatus);
        if (health is not null)
        {
            Assert.True(live.DiskPresent);
            Assert.Equal(SmartHealthScanner.DescribeBusType(bus), live.BusType);
        }
        Assert.Equal("not-a-number", invalid.DiskId);
        Assert.Equal(SmartScanGrade.Unavailable, invalid.Grade);
    }

    [Fact]
    public void Assess_CompleteEvidence_PopulatesEveryResultProperty()
        => AssertCompleteResult(SmartHealthScanner.Assess(Disk(), 4, CompleteEvidence(), ScanTime));

    [Theory]
    [MemberData(nameof(AccessModes))]
    public void Assess_AccessModesAndGrades(bool present, bool reliability, ushort? health, ushort[] operational,
        string status, string bus, string expectedAccess, SmartScanGrade expectedGrade)
    {
        var evidence = new SmartHealthScanner.Evidence(present ? Detected() : null, null, health, operational,
            status, bus, ReliabilityAvailable: reliability);
        var result = SmartHealthScanner.Assess(Disk(), 0, evidence, ScanTime);
        Assert.Equal(expectedAccess, result.SmartAccess);
        Assert.Equal(expectedGrade, result.Grade);
    }

    public static TheoryData<bool, bool, ushort?, ushort[], string, string, string, SmartScanGrade> AccessModes => new()
    {
        { false, false, null, [], "Unknown", "Unknown", "Not exposed to this process", SmartScanGrade.Unavailable },
        { true, false, 0, [2], "OK", "USB", "Not exposed by USB bridge", SmartScanGrade.Limited },
        { true, true, 0, [2], "OK", "SATA", "Windows reliability counters", SmartScanGrade.Healthy },
    };

    [Fact]
    public void Assess_DirectOnly_UsesDirectAccess()
    {
        var result = SmartHealthScanner.Assess(Disk(), 0,
            new SmartHealthScanner.Evidence(Detected(), Direct(), 0, [2], "OK"), ScanTime);
        Assert.Equal("Direct NVMe SMART/Health", result.SmartAccess);
    }

    [Fact]
    public void Assess_AllFindingsAndCriticalSummary()
    {
        var direct = new SmartLifetimeReader.SmartLifetime(10, 20, 7, 55, 91, 3, 100, 2, 4);
        var evidence = new SmartHealthScanner.Evidence(Detected(), direct, 2, [13],
            "Error", "USB", "FW", 70, 11, 2, 12, 3, true);
        var result = SmartHealthScanner.Assess(Disk(), 1, evidence, ScanTime);

        Assert.Equal(SmartScanGrade.Critical, result.Grade);
        Assert.Equal("Drive health warning detected", result.Headline);
        Assert.Contains("Back up important data now", result.Summary);
        Assert.Contains(result.Findings, f => f.Contains("controller error."));
        Assert.Contains(result.Findings, f => f.Contains("55\u00B0C"));
        Assert.Contains(result.Findings, f => f.Contains("7%"));
        Assert.Contains(result.Findings, f => f.Contains("91%"));
        Assert.Contains(result.Findings, f => f.Contains("0x03") && f.Contains("available spare below threshold; temperature outside its threshold"));
        Assert.Contains(result.Findings, f => f.Contains("4 media"));
        Assert.Contains(result.Findings, f => f.Contains("2 read, 3 write"));
        Assert.Contains(result.Findings, f => f.StartsWith("Recommended:"));
    }

    [Fact]
    public void Assess_AttentionUsesPluralAndLimitedFindings()
    {
        var usb = SmartHealthScanner.Assess(Disk(), 2,
            new SmartHealthScanner.Evidence(Detected(), BusType: "USB", HealthStatus: 0, OperationalStatus: [2], DeviceStatus: "OK"), ScanTime);
        var sata = SmartHealthScanner.Assess(Disk(), 0,
            new SmartHealthScanner.Evidence(Detected(), BusType: "SATA", HealthStatus: 0, OperationalStatus: [2], DeviceStatus: "OK"), ScanTime);
        Assert.Equal(SmartScanGrade.Attention, usb.Grade);
        Assert.Contains("2 controller errors", usb.Summary);
        Assert.Contains(usb.Findings, f => f.Contains("USB bridge"));
        Assert.Contains(sata.Findings, f => f.Contains("unavailable to this process"));
    }

    [Fact]
    public void Assess_HealthyAndLimitedSummaries()
    {
        var healthy = SmartHealthScanner.Assess(Disk(), 0,
            new SmartHealthScanner.Evidence(Detected(), Direct(), 0, [2], "OK", "NVMe"), ScanTime);
        var limited = SmartHealthScanner.Assess(Disk(), 0,
            new SmartHealthScanner.Evidence(Detected(), BusType: "USB", HealthStatus: 0, OperationalStatus: [2], DeviceStatus: "OK"), ScanTime);
        Assert.Equal("No drive-level warning signs detected", healthy.Headline);
        Assert.Contains("point-in-time", healthy.Summary);
        Assert.Equal("Windows reports healthy; SMART access is limited", limited.Headline);
        Assert.Contains("USB path", limited.Summary);
    }

    [Fact]
    public void Assess_WarningHealthAndSingleControllerErrorCoverNestedPolicies()
    {
        var warning = SmartHealthScanner.Assess(Disk(), 0,
            new SmartHealthScanner.Evidence(Detected(), Direct(), 1, [], "OK"), ScanTime);
        var single = SmartHealthScanner.Assess(Disk(), 1,
            new SmartHealthScanner.Evidence(Detected(), Direct(), 0, [2], "OK"), ScanTime);

        Assert.Equal(SmartScanGrade.Attention, warning.Grade);
        Assert.Equal("Windows reports a storage warning", warning.Headline);
        Assert.Contains("Windows storage health is Warning", warning.Summary);
        Assert.Contains("1 controller error.", single.Summary);
    }

    [Fact]
    public void Assess_ZeroIoCounters_ReportWearButNoLifetimeTotals()
    {
        var result = SmartHealthScanner.Assess(Disk(), 0,
            new SmartHealthScanner.Evidence(Detected(), new SmartLifetimeReader.SmartLifetime(0, 0, 95), 0, [2], "OK", "NVMe"), ScanTime);

        Assert.Equal(95, result.WearPercent);
        Assert.Null(result.LifetimeBytesWritten);
        Assert.Null(result.LifetimeBytesRead);
    }

    [Fact]
    public void BuildEvidence_WindowsPredictiveFailureIsReportedAndCritical()
    {
        // Issue #4: Windows reported Warning / Predictive Failure / Media Error while direct NVMe
        // SMART carried no warning, and the scan used to report Healthy / OK regardless.
        var storage = new SmartHealthScanner.WindowsStorageDisk(
            "Samsung MZVLQ1T0HBLB-00B00", "S5XXNE0R", "FXM7301Q", 17, 1, [5], ["Media Error"], null);
        var win32 = new SmartHealthScanner.Win32Disk("Samsung model", "ignored", "ignored", "Pred Fail");
        var direct = new SmartLifetimeReader.SmartLifetime(1_000, 2_000, 37, 65, 100, 0, 300, 4, 0);

        var evidence = SmartHealthScanner.BuildEvidence(Disk("0"), storage, win32, direct);
        var result = SmartHealthScanner.Assess(Disk("0"), 0, evidence, ScanTime);

        Assert.Equal(SmartScanGrade.Critical, result.Grade);
        Assert.Equal("Warning", result.WindowsHealth);
        Assert.Equal("Predictive failure", result.OperationalStatus);
        Assert.Equal("Pred Fail", result.DeviceStatus);
        Assert.Equal("NVMe", result.BusType);
        Assert.Equal("FXM7301Q", result.FirmwareVersion);
        Assert.Equal("Samsung MZVLQ1T0HBLB-00B00", result.Model);
        Assert.Equal("S5XXNE0R", result.SerialNumber);
        Assert.Equal("Direct NVMe SMART/Health", result.SmartAccess);
        Assert.Contains("Windows health is Warning; operational status is Predictive failure", result.Summary);
        Assert.Contains("Windows operational details: Media Error.", result.Findings);
        Assert.DoesNotContain(result.Findings, f => f.Contains("media/data-integrity"));
    }

    [Fact]
    public void BuildEvidence_MapsReliabilityCountersAndWin32Fallbacks()
    {
        var reliability = new SmartHealthScanner.WindowsReliability(71, 5, 2, 6, 3);
        var storage = new SmartHealthScanner.WindowsStorageDisk("", "", "", 11, 0, [2], [], reliability);
        var win32 = new SmartHealthScanner.Win32Disk("WDC WDS500G2B0A", "21045Z", "411000WD", "OK");

        var evidence = SmartHealthScanner.BuildEvidence(Disk(), storage, win32, null);
        var result = SmartHealthScanner.Assess(Disk(), 0, evidence, ScanTime);

        Assert.True(result.DiskPresent);
        Assert.Equal("WDC WDS500G2B0A", result.Model);
        Assert.Equal("21045Z", result.SerialNumber);
        Assert.Equal("411000WD", result.FirmwareVersion);
        Assert.Equal("SATA", result.BusType);
        Assert.Equal("Windows reliability counters", result.SmartAccess);
        Assert.Equal(71, result.TemperatureMaxC);
        Assert.Equal(5, result.ReadErrorsTotal);
        Assert.Equal(2, result.ReadErrorsUncorrected);
        Assert.Equal(6, result.WriteErrorsTotal);
        Assert.Equal(3, result.WriteErrorsUncorrected);
        Assert.Equal(SmartScanGrade.Critical, result.Grade);
        Assert.Contains(result.Findings, f => f.StartsWith("Windows reliability counters report uncorrected errors: 2 read, 3 write"));
    }

    [Fact]
    public void BuildEvidence_UnreportedWindowsHealthIsNeverPresentedAsHealthy()
    {
        var directOnly = SmartHealthScanner.Assess(Disk("0"), 0,
            SmartHealthScanner.BuildEvidence(Disk("0"), null, null, Direct()), ScanTime);
        var win32Only = SmartHealthScanner.Assess(Disk(), 2,
            SmartHealthScanner.BuildEvidence(Disk(), null, new SmartHealthScanner.Win32Disk("", "", "", "OK"), null), ScanTime);
        var nowhere = SmartHealthScanner.BuildEvidence(Disk(), null, null, null);

        Assert.Equal(SmartScanGrade.Healthy, directOnly.Grade);
        Assert.Equal("Not reported", directOnly.WindowsHealth);
        Assert.Equal("Not reported", directOnly.OperationalStatus);
        Assert.Equal("Not reported", directOnly.DeviceStatus);
        Assert.Equal("NVMe", directOnly.BusType);
        Assert.Contains("Windows did not report storage health", directOnly.Summary);

        Assert.Equal(SmartScanGrade.Attention, win32Only.Grade);
        Assert.Equal("Not reported", win32Only.WindowsHealth);
        Assert.Contains("Windows did not report storage health", win32Only.Summary);
        Assert.DoesNotContain("reports Not reported", win32Only.Summary);

        var limited = SmartHealthScanner.Assess(Disk(), 0,
            SmartHealthScanner.BuildEvidence(Disk(), null, new SmartHealthScanner.Win32Disk("", "", "", "OK"), null), ScanTime);
        Assert.Equal(SmartScanGrade.Limited, limited.Grade);
        Assert.Equal("SMART access is limited", limited.Headline);
        Assert.Contains("Windows did not report storage health", limited.Summary);

        // A disk no source can locate is not present, rather than being assumed connected.
        Assert.Null(nowhere.DetectedDisk);
        Assert.Equal(SmartScanGrade.Unavailable, SmartHealthScanner.Assess(Disk(), 0, nowhere, ScanTime).Grade);
    }

    [Fact]
    public void Assess_TemperatureOnlyNvmeWarningNeedsAttentionAndIsNamed()
    {
        var hot = new SmartLifetimeReader.SmartLifetime(1_000, 2_000, 37, 88, 100, 0x02, 300, 4, 0);
        var result = SmartHealthScanner.Assess(Disk(), 0,
            new SmartHealthScanner.Evidence(Detected(), hot, 0, [2], "OK", "NVMe"), ScanTime);

        Assert.Equal(SmartScanGrade.Attention, result.Grade);
        Assert.Equal("Drive temperature warning", result.Headline);
        Assert.Contains("NVMe critical warning 0x02 (direct SMART): temperature outside its threshold.", result.Findings);
    }

    [Theory]
    [InlineData(0x00, "none")]
    [InlineData(0x02, "temperature outside its threshold")]
    [InlineData(0x3F, "available spare below threshold; temperature outside its threshold; reliability degraded by media or internal errors; media placed in read-only mode; volatile memory backup failed; persistent memory region read-only or unreliable")]
    [InlineData(0xC0, "reserved bits set")]
    public void DescribeNvmeCriticalWarning_NamesEachFlag(int warning, string expected)
        => Assert.Equal(expected, SmartHealthScanner.DescribeNvmeCriticalWarning(warning));

    [Theory]
    [MemberData(nameof(CriticalSignals))]
    public void DetermineGrade_EachCriticalSignalWins(ushort? health, ushort[] operations, string status,
        int? warning, long? media, long? read, long? write)
        => Assert.Equal(SmartScanGrade.Critical, SmartHealthScanner.DetermineGrade(
            true, true, health, operations, status, warning, media, read, write, 1));

    public static TheoryData<ushort?, ushort[], string, int?, long?, long?, long?> CriticalSignals => new()
    {
        { 2, [2], "OK", 0, 0, 0, 0 },
        { 0, [5], "OK", 0, 0, 0, 0 }, { 0, [6], "OK", 0, 0, 0, 0 },
        { 0, [7], "OK", 0, 0, 0, 0 }, { 0, [13], "OK", 0, 0, 0, 0 },
        { 0, [16], "OK", 0, 0, 0, 0 }, { 0, [2], "Error", 0, 0, 0, 0 },
        { 0, [2], "Pred Fail", 0, 0, 0, 0 }, { 0, [2], "OK", 1, 0, 0, 0 },
        { 0, [2], "OK", 0, 1, 0, 0 }, { 0, [2], "OK", 0, 0, 1, 0 },
        { 0, [2], "OK", 0, 0, 0, 1 },
        { 0, [2], "NonRecover", 0, 0, 0, 0 }, { 0, [2], "Lost Comm", 0, 0, 0, 0 },
        { 0, [2], "OK", 0x06, 0, 0, 0 }, { 0, [2], "OK", 0x80, 0, 0, 0 },
    };

    [Theory]
    [InlineData((ushort)1, "OK", 0, 0)]
    [InlineData((ushort)0, "Degraded", 0, 0)]
    [InlineData((ushort)0, "Stressed", 0, 0)]
    [InlineData((ushort)0, "No Contact", 0, 0)]
    [InlineData((ushort)0, "OK", 0x02, 0)]
    [InlineData((ushort)0, "OK", 0, 1)]
    public void DetermineGrade_AttentionSignals(ushort health, string status, int warning, int errors)
        => Assert.Equal(SmartScanGrade.Attention, SmartHealthScanner.DetermineGrade(
            true, true, health, [2], status, warning, 0, 0, 0, errors));

    [Theory]
    [InlineData((ushort)3)]
    [InlineData((ushort)4)]
    [InlineData((ushort)12)]
    public void DetermineGrade_AttentionOperationalSignals(ushort operation)
        => Assert.Equal(SmartScanGrade.Attention, SmartHealthScanner.DetermineGrade(
            true, true, 0, [operation], "OK", 0, 0, 0, 0, 0));

    [Fact]
    public void DetermineGrade_CoversMissingHealthyAndLimited()
    {
        Assert.Equal(SmartScanGrade.Unavailable, SmartHealthScanner.DetermineGrade(false, true, 2, [6], "Error", 1, 1, 1, 1, 1));
        Assert.Equal(SmartScanGrade.Healthy, SmartHealthScanner.DetermineGrade(true, true, 0, null, "OK", 0, 0, 0, 0, 0));
        Assert.Equal(SmartScanGrade.Limited, SmartHealthScanner.DetermineGrade(true, false, 0, [], "OK", 0, 0, 0, 0, 0));
        Assert.Equal(SmartScanGrade.Healthy, SmartHealthScanner.DetermineGrade(true, true, null, [], "OK", 0, 0, 0, 0, 0));
    }

    [Theory]
    [InlineData(null, "Not reported")]
    [InlineData((ushort)0, "Healthy")]
    [InlineData((ushort)1, "Warning")]
    [InlineData((ushort)2, "Unhealthy")]
    [InlineData((ushort)5, "Unknown")]
    [InlineData((ushort)99, "Status 99")]
    public void DescribeHealthStatus_AllArms(ushort? value, string expected)
        => Assert.Equal(expected, SmartHealthScanner.DescribeHealthStatus(value));

    [Theory]
    [InlineData(null, "Unknown")]
    [InlineData((ushort)0, "Unknown")]
    [InlineData((ushort)1, "SCSI")]
    [InlineData((ushort)2, "ATAPI")]
    [InlineData((ushort)3, "ATA")]
    [InlineData((ushort)4, "IEEE 1394")]
    [InlineData((ushort)6, "Fibre Channel")]
    [InlineData((ushort)7, "USB")]
    [InlineData((ushort)8, "RAID")]
    [InlineData((ushort)9, "iSCSI")]
    [InlineData((ushort)10, "SAS")]
    [InlineData((ushort)11, "SATA")]
    [InlineData((ushort)12, "SD")]
    [InlineData((ushort)13, "MMC")]
    [InlineData((ushort)14, "Virtual")]
    [InlineData((ushort)15, "File-backed virtual")]
    [InlineData((ushort)16, "Storage Spaces")]
    [InlineData((ushort)17, "NVMe")]
    [InlineData((ushort)18, "Storage-class memory")]
    [InlineData((ushort)19, "UFS")]
    [InlineData((ushort)99, "Bus 99")]
    public void DescribeBusType_AllArms(ushort? value, string expected)
        => Assert.Equal(expected, SmartHealthScanner.DescribeBusType(value));

    [Fact]
    public void DescribeOperationalStatus_AllArmsAndDuplicates()
    {
        Assert.Equal("Not reported", SmartHealthScanner.DescribeOperationalStatus([]));
        Assert.Equal("Unknown, Other, OK, Degraded, Stressed, Predictive failure, Error, Non-recoverable error, Starting, Stopping, Stopped, In service, No contact, Lost communication, Aborted, Dormant, Supporting entity in error, Completed, Power mode, Status 99",
            SmartHealthScanner.DescribeOperationalStatus([0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 99, 2]));
    }

    private static SmartHealthScanner.Evidence CompleteEvidence() => new(
        Detected(), Direct(), 0, [2], "OK", "NVMe", " FW ", 60, 101, 0, 202, 0, true);

    private static SmartLifetimeReader.SmartLifetime Direct() => new(1_000, 2_000, 5, 42, 95, 0, 300, 4, 0);

    private static void AssertCompleteResult(SmartHealthScanResult result)
    {
        Assert.Equal("2", result.DiskId); Assert.Equal(@"\\.\PhysicalDrive2", result.DevicePath);
        Assert.Contains("F:", result.DisplayName); Assert.Equal("Detected model", result.Model);
        Assert.Equal("SERIAL", result.SerialNumber); Assert.Equal("FW", result.FirmwareVersion);
        Assert.Equal("NVMe", result.BusType); Assert.Equal("Healthy", result.WindowsHealth);
        Assert.Equal("OK", result.OperationalStatus); Assert.Equal("OK", result.DeviceStatus);
        Assert.Equal("Direct NVMe + Windows counters", result.SmartAccess); Assert.Equal(ScanTime, result.ScannedUtc);
        Assert.True(result.DiskPresent); Assert.True(result.SmartTelemetryAvailable); Assert.Equal(4, result.ControllerErrorCount);
        Assert.Equal(42, result.TemperatureC); Assert.Equal(60, result.TemperatureMaxC); Assert.Equal(5, result.WearPercent);
        Assert.Equal(95, result.AvailableSparePercent); Assert.Equal(0, result.CriticalWarning); Assert.Equal(300, result.PowerOnHours);
        Assert.Equal(4, result.UnsafeShutdowns); Assert.Equal(0, result.MediaErrors); Assert.Equal(101, result.ReadErrorsTotal);
        Assert.Equal(0, result.ReadErrorsUncorrected); Assert.Equal(202, result.WriteErrorsTotal); Assert.Equal(0, result.WriteErrorsUncorrected);
        Assert.Equal(1_000, result.LifetimeBytesWritten); Assert.Equal(2_000, result.LifetimeBytesRead);
        Assert.Equal(SmartScanGrade.Attention, result.Grade); Assert.Equal("Connection instability needs attention", result.Headline);
        Assert.Contains("4 controller errors", result.Summary); Assert.NotEmpty(result.Findings);
    }

    private sealed class RecordingProgress : IProgress<string>
    {
        public List<string> Messages { get; } = [];
        public void Report(string value) => Messages.Add(value);
    }

    private sealed class FixedTimeProvider(DateTime utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utc);
    }
}
