using DiskActivityMonitor.Core;
using DiskActivityMonitor.Core.Alerts;
using DiskActivityMonitor.Core.Configuration;
using DiskActivityMonitor.Core.Data;
using DiskActivityMonitor.Core.Models;

namespace DiskActivityMonitor.Tests;

public sealed class ControllerErrorAlertTests : IDisposable
{
    private readonly string _dbPath;
    private readonly MonitorRepository _repo;
    private readonly AlertEngine _engine;

    public ControllerErrorAlertTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"dam_controller_{Guid.NewGuid():N}.db");
        _repo = new MonitorRepository(databasePath: _dbPath);
        _repo.EnsureSchema();
        _engine = new AlertEngine(_repo);
    }

    public void Dispose()
    {
        foreach (var file in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(_dbPath) + "*"))
            try { File.Delete(file); } catch { }
    }

    private static DiskInfo MakeDisk(string id = "2", string volumes = "F:") => new()
    {
        DiskId = id,
        InstanceName = $"{id} {volumes}",
        DeviceNumber = int.Parse(id),
        FriendlyName = "Test USB Disk",
        Volumes = volumes,
        MediaType = DiskMediaType.Hdd,
    };

    private static DiskControllerErrorSummary MakeErrors(DateTime nowUtc, int count, string diskId = "2") => new()
    {
        DiskId = diskId,
        DevicePath = $@"\Device\Harddisk{diskId}\DR{diskId}",
        Count = count,
        FirstUtc = nowUtc.AddDays(-7),
        LatestUtc = nowUtc.AddMinutes(-2),
    };

    [Fact]
    public void EvaluateControllerErrors_AtWarningThreshold_RaisesMappedWarning()
    {
        var now = new DateTime(2026, 7, 28, 20, 0, 0, DateTimeKind.Utc);
        var cfg = new AppConfig
        {
            ControllerErrorWindowDays = 14,
            ControllerErrorWarnCount = 3,
            ControllerErrorCriticalCount = 10,
        };

        var alerts = _engine.EvaluateControllerErrors([MakeDisk()], [MakeErrors(now, 3)], cfg, now);

        var alert = Assert.Single(alerts);
        Assert.Equal("disk-controller:2", alert.RuleKey);
        Assert.Equal(AlertSeverity.Warning, alert.Severity);
        Assert.Contains("F:", alert.Title);
        Assert.Contains("3 Disk event 11 controller errors", alert.Message);
        Assert.Contains(@"\Device\Harddisk2\DR2", alert.Message);
        Assert.Contains("Healthy/Online", alert.Message);
        Assert.Contains($"({LocalTimeDisplay.ZoneId()})", alert.Message);
        Assert.Equal(3, alert.Value);
        Assert.Equal(3, alert.Threshold);
    }

    [Fact]
    public void EvaluateControllerErrors_WritesTheAlertInTheConfiguredLanguageAndRestoresTheCulture()
    {
        var now = new DateTime(2026, 7, 28, 20, 0, 0, DateTimeKind.Utc);
        var english = Assert.Single(_engine.EvaluateControllerErrors(
            [MakeDisk()], [MakeErrors(now, 42)],
            new AppConfig { ControllerErrorWarnCount = 3, ControllerErrorCriticalCount = 10, AlertLanguage = "en" }, now));
        var culture = System.Globalization.CultureInfo.CurrentUICulture;

        var engine = new AlertEngine(_repo);
        var chinese = Assert.Single(engine.EvaluateControllerErrors(
            [MakeDisk(id: "3", volumes: "G:")], [MakeErrors(now, 42, "3")],
            new AppConfig { ControllerErrorWarnCount = 3, ControllerErrorCriticalCount = 10, AlertLanguage = "zh-Hans" }, now));

        Assert.StartsWith("Repeated controller errors", english.Title);
        Assert.DoesNotContain("Repeated controller errors", chinese.Title);
        Assert.Contains("G:", chinese.Title);
        Assert.Matches(@"\p{IsCJKUnifiedIdeographs}", chinese.Title);
        Assert.Matches(@"\p{IsCJKUnifiedIdeographs}", chinese.Message);
        Assert.Equal(culture, System.Globalization.CultureInfo.CurrentUICulture);
    }

    [Fact]
    public void EvaluateControllerErrors_AtCriticalThreshold_RaisesCritical()
    {
        var now = new DateTime(2026, 7, 28, 20, 0, 0, DateTimeKind.Utc);
        var cfg = new AppConfig { ControllerErrorWarnCount = 3, ControllerErrorCriticalCount = 10 };

        var alert = Assert.Single(_engine.EvaluateControllerErrors([MakeDisk()], [MakeErrors(now, 42)], cfg, now));

        Assert.Equal(AlertSeverity.Critical, alert.Severity);
        Assert.StartsWith("Repeated controller errors", alert.Title);
        Assert.Equal(42, alert.Value);
        Assert.Equal(10, alert.Threshold);
    }

    [Fact]
    public void EvaluateControllerErrors_BelowWarningThreshold_ReturnsEmpty()
    {
        var now = DateTime.UtcNow;
        var cfg = new AppConfig { ControllerErrorWarnCount = 3, ControllerErrorCriticalCount = 10 };

        var alerts = _engine.EvaluateControllerErrors([MakeDisk()], [MakeErrors(now, 2)], cfg, now);

        Assert.Empty(alerts);
    }

    [Fact]
    public void EvaluateControllerErrors_Disabled_ReturnsEmpty()
    {
        var now = DateTime.UtcNow;
        var cfg = new AppConfig { EnableControllerErrorAlerts = false };

        var alerts = _engine.EvaluateControllerErrors([MakeDisk()], [MakeErrors(now, 42)], cfg, now);

        Assert.Empty(alerts);
    }

    [Fact]
    public void EvaluateControllerErrors_UnknownDisk_UsesPhysicalDiskLabel()
    {
        var now = DateTime.UtcNow;
        var cfg = new AppConfig { ControllerErrorWarnCount = 3 };

        var alert = Assert.Single(_engine.EvaluateControllerErrors([], [MakeErrors(now, 3, "3")], cfg, now));

        Assert.Contains("Harddisk3", alert.Title);
        Assert.Contains("not currently present", alert.Message);
    }

    [Fact]
    public void EvaluateControllerErrors_MapsTheEventNumberToTheDriveAttachedThereNow()
    {
        // Issue #10: the event log names Windows disk 2. A drive recorded under id "2" that is no longer
        // attached must not be blamed; the drive Windows numbers 2 today is the one at that path.
        var now = DateTime.UtcNow;
        var departed = new DiskInfo
        {
            DiskId = "2", InstanceName = "2 E:", FriendlyName = "Departed USB Disk", Volumes = "E:", MediaType = DiskMediaType.Hdd,
        };
        var current = new DiskInfo
        {
            DiskId = "5", InstanceName = "2 F:", DeviceNumber = 2, FriendlyName = "Current USB Disk", Volumes = "F:", MediaType = DiskMediaType.Hdd,
        };

        var alert = Assert.Single(_engine.EvaluateControllerErrors(
            [departed, current], [MakeErrors(now, 3)], new AppConfig { ControllerErrorWarnCount = 3 }, now));

        Assert.Equal("disk-controller:2", alert.RuleKey);
        Assert.Contains("F:", alert.Title);
        Assert.Contains("Current USB Disk", alert.Message);
        Assert.DoesNotContain("Departed", alert.Message);
    }

    [Fact]
    public void EvaluateControllerErrors_WithinCooldown_SuppressesRepeat()
    {
        var now = new DateTime(2026, 7, 28, 20, 0, 0, DateTimeKind.Utc);
        var cfg = new AppConfig
        {
            ControllerErrorWarnCount = 3,
            ControllerErrorCriticalCount = 10,
            AlertCooldownMinutes = 5,
        };

        Assert.Single(_engine.EvaluateControllerErrors([MakeDisk()], [MakeErrors(now, 13)], cfg, now));
        var repeat = _engine.EvaluateControllerErrors([MakeDisk()], [MakeErrors(now.AddMinutes(2), 13)], cfg, now.AddMinutes(2));

        Assert.Empty(repeat);
    }

    [Fact]
    public void EvaluateControllerErrors_ZeroWarningAndGlobalSnoozeSuppress()
    {
        var now = DateTime.UtcNow;
        Assert.Empty(_engine.EvaluateControllerErrors([MakeDisk()], [MakeErrors(now, 42)],
            new AppConfig { ControllerErrorWarnCount = 0 }, now));

        _repo.SnoozeAllAlerts(now.AddHours(1));
        Assert.Empty(_engine.EvaluateControllerErrors([MakeDisk()], [MakeErrors(now, 42)],
            new AppConfig { ControllerErrorWarnCount = 1 }, now));
    }

    [Fact]
    public void EvaluateControllerErrors_DisabledCriticalAndSingleEventUseWarningSingular()
    {
        var now = DateTime.UtcNow;
        var alert = Assert.Single(_engine.EvaluateControllerErrors([MakeDisk()], [MakeErrors(now, 1)],
            new AppConfig { ControllerErrorWarnCount = 1, ControllerErrorCriticalCount = 0 }, now));

        Assert.Equal(AlertSeverity.Warning, alert.Severity);
        Assert.Contains("1 Disk event 11 controller error for", alert.Message);
    }
}