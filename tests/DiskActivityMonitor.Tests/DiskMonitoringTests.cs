using DiskActivityMonitor.Core.Alerts;
using DiskActivityMonitor.Core.Collection;
using DiskActivityMonitor.Core.Configuration;
using DiskActivityMonitor.Core.Data;
using DiskActivityMonitor.Core.Models;
using DiskActivityMonitor.Service;

namespace DiskActivityMonitor.Tests;

/// <summary>
/// Which drives are monitored, by type or by the user's choice, that a scan does not ask the others for
/// SMART data, and that they raise no alerts. The collector, CLI and tray sides are covered next to the
/// rest of those classes' tests.
/// </summary>
public sealed class DiskMonitoringTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"dam_monitoring_{Guid.NewGuid():N}.db");
    private readonly string _configPath = Path.Combine(Path.GetTempPath(), $"dam_monitoring_{Guid.NewGuid():N}.json");

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (string file in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(_dbPath) + "*"))
            try { File.Delete(file); } catch { }
        try { File.Delete(_configPath); } catch { }
    }

    private MonitorRepository CreateRepo()
    {
        var repo = new MonitorRepository(_dbPath);
        repo.EnsureSchema();
        return repo;
    }

    private static DiskInfo Drive(int number, string letter, DiskMediaType media = DiskMediaType.Ssd, string? volumes = null) => new()
    {
        DiskId = $"{number}",
        InstanceName = $"{number} {volumes}".Trim(),
        DeviceNumber = number,
        UniqueId = $"eui.{letter}",
        SerialNumber = $"SERIAL-{letter}",
        FriendlyName = $"Drive {letter}",
        Volumes = volumes ?? "",
        SizeBytes = 1_000_000,
        MediaType = media,
        HasStorageMetadata = true,
    };

    // ------------------------------------------------------------- settings

    [Theory]
    [InlineData(DiskMediaType.Ssd, true)]
    [InlineData(DiskMediaType.Scm, true)]
    [InlineData(DiskMediaType.Unknown, false)]
    [InlineData(DiskMediaType.Hdd, false)]
    [InlineData(DiskMediaType.Virtual, false)]
    public void WithoutAChoice_TheTypeDecides_ExceptForTheDriveWindowsRunsFrom(DiskMediaType type, bool monitored)
    {
        string windows = Environment.GetEnvironmentVariable("SystemDrive")!;
        var cfg = new AppConfig();

        Assert.Equal(monitored, cfg.IsDiskMonitored(Drive(0, "A", type)));
        Assert.Equal(monitored, cfg.IsDiskMonitored(Drive(0, "A", type, "X: Y:")));
        Assert.True(cfg.IsDiskMonitored(Drive(0, "A", type, $"X: {windows}")));
    }

    [Fact]
    public void SetDiskMonitored_OverridesTheTypeEitherWayAndRecordsWhichDriveItIs()
    {
        var cfg = new AppConfig();
        DiskInfo ssd = Drive(0, "A"), hdd = Drive(1, "B", DiskMediaType.Hdd);
        Assert.Equal([ssd], cfg.MonitoredDisks([ssd, hdd]));

        cfg.SetDiskMonitored(ssd, false);
        cfg.SetDiskMonitored(hdd, true);

        Assert.Equal([hdd], cfg.MonitoredDisks([ssd, hdd]));
        Assert.Equal("SERIAL-B", cfg.DiskIdentities["1"].Serial);

        cfg.SetDiskMonitored(ssd, true);
        cfg.SetDiskMonitored(hdd, false);
        Assert.Equal([ssd], cfg.MonitoredDisks([ssd, hdd]));
    }

    [Fact]
    public void DisksToShow_IsTheMonitoredDrivesOrEveryDriveWhenNoneIsMonitored()
    {
        DiskInfo[] disks = [Drive(0, "A"), Drive(1, "B")];

        Assert.Equal([disks[0]], new AppConfig { DiskMonitoring = { ["1"] = false } }.DisksToShow(disks));
        Assert.Equal(disks, new AppConfig { DiskMonitoring = { ["0"] = false, ["1"] = false } }.DisksToShow(disks));
    }

    [Fact]
    public void DiskMonitoring_IsSavedAndTolerateANullLeftByHandEditing()
    {
        var choices = new Dictionary<string, bool> { ["1"] = true, ["disk-3"] = false };
        using (var store = new ConfigStore(_configPath))
            store.Update(cfg => cfg.DiskMonitoring = new(choices));
        using (var reopened = new ConfigStore(_configPath))
        {
            Assert.Equal(choices, reopened.Current.DiskMonitoring);
            // Current is a copy, so changing it changes nothing until it is saved.
            reopened.Current.DiskMonitoring.Clear();
            Assert.Equal(choices, reopened.Current.DiskMonitoring);
        }

        File.WriteAllText(_configPath, """{ "diskMonitoring": null, "sampleIntervalSeconds": 7 }""");
        using var edited = new ConfigStore(_configPath);
        Assert.Empty(edited.Current.DiskMonitoring);
        Assert.Equal(7, edited.Current.SampleIntervalSeconds);
    }

    // ----------------------------------------------------------------- scan

    [Fact]
    public void BuildDiskMap_AsksOnlyMonitoredDrivesForSmartData()
    {
        // Disk numbers no machine has, so nothing real is read.
        IReadOnlyList<DiskInfo>? identified = null;
        var disks = DiskDetector.BuildDiskMap(["9998 Y:", "9999 Z:"], found =>
        {
            identified = found.ToList();
            return new HashSet<int> { 9999 };
        });

        Assert.Equal([9998, 9999], identified!.Select(disk => disk.DeviceNumber!.Value));
        Assert.Equal([false, true], disks.Select(disk => disk.SmartNotRead));
        Assert.All(DiskDetector.BuildDiskMap(["9999 Z:"]), disk => Assert.False(disk.SmartNotRead));
    }

    [Fact]
    public void FindDiskIds_NamesTheIdsAScanWillRecordWithoutRecordingAnything()
    {
        // The database knows drive A; the settings alone know drive B.
        var reserved = new Dictionary<string, DiskIdentity>
        {
            ["7"] = new() { UniqueId = "eui.B", Serial = "SERIAL-B", SizeBytes = 1_000_000, Model = "Drive B" },
        };
        MonitorRepository repo = CreateRepo();
        repo.RegisterDetectedDisks([Drive(0, "A")], Now);

        // Drive A moved to disk 2, drive B took disk 0, and nothing is known about disk 1, which was never seen.
        List<DiskInfo> scan = [Drive(0, "B"), new DiskInfo { DiskId = "1", InstanceName = "1 E:", DeviceNumber = 1, Volumes = "E:" }, Drive(2, "A")];
        Dictionary<int, string> found = repo.FindDiskIds(scan, reserved);

        Assert.Equal("7", found[0]);
        Assert.Equal("0", found[2]);
        Assert.Equal(["0"], repo.GetDisks().Select(disk => disk.DiskId));
        Assert.Equal(0, Assert.Single(repo.GetDisks()).DeviceNumber);

        DiskRegistration recorded = repo.RegisterDetectedDisks(scan, Now.AddMinutes(5), reserved);
        Assert.Equal(
            recorded.Attached.OrderBy(disk => disk.DeviceNumber).Select(disk => (disk.DeviceNumber!.Value, disk.DiskId)),
            found.OrderBy(pair => pair.Key).Select(pair => (pair.Key, pair.Value)));
        Assert.Equal(recorded.UnresolvedDiskNumbers.Order(), scan.Select(disk => disk.DeviceNumber!.Value).Except(found.Keys).Order());
    }

    [Fact]
    public void DriveNotAskedForSmartData_KeepsItsStoredWearAndLifetime()
    {
        MonitorRepository repo = CreateRepo();
        DiskInfo Scan(int? wear, long? lifetime, bool notRead)
        {
            DiskInfo disk = Drive(0, "A");
            disk.WearPercent = wear;
            disk.LifetimeBytesWritten = lifetime;
            disk.SmartNotRead = notRead;
            return disk;
        }
        repo.RegisterDetectedDisks([Scan(7, 5_000, notRead: false)], Now);

        repo.RegisterDetectedDisks([Scan(null, null, notRead: true)], Now.AddMinutes(5));
        DiskInfo stored = Assert.Single(repo.GetDisks());
        Assert.Equal((7, 5_000L), (stored.WearPercent, stored.LifetimeBytesWritten));

        // A drive that was asked and reported no wear has none to show.
        repo.RegisterDetectedDisks([Scan(null, null, notRead: false)], Now.AddMinutes(10));
        Assert.Null(Assert.Single(repo.GetDisks()).WearPercent);
    }

    // -------------------------------------------------------- drive letters

    [Fact]
    public void LettersOn_FollowsTheVolumeDriverRatherThanTheCounterName()
    {
        var volumeDisks = new Dictionary<string, int[]> { ["D:"] = [0, 1], ["C:"] = [0], ["W:"] = [7] };

        Assert.Equal("C: D:", VolumeDisks.LettersOn(0, volumeDisks, "C:"));
        // The letter was assigned after the drive arrived, so the counter name lacks it.
        Assert.Equal("W:", VolumeDisks.LettersOn(7, volumeDisks, ""));
        // Without an answer about a disk the counter name counts, except for a letter that is on another disk now.
        Assert.Equal("R:", VolumeDisks.LettersOn(6, volumeDisks, "R: W:"));
        Assert.Equal("", VolumeDisks.LettersOn(8, volumeDisks, ""));
    }

    [Fact]
    public void VolumeDisks_FindsTheDiskBehindTheWindowsDrive()
        => Assert.NotEmpty(VolumeDisks.Read()[Environment.GetEnvironmentVariable("SystemDrive")!]);

    [Fact]
    public void LettersMadeWithSubst_AreNoVolumes()
    {
        var targets = new Dictionary<string, string>
        {
            ["C:"] = @"\Device\HarddiskVolume3",
            ["S:"] = @"\??\C:\Projects",
            ["T:"] = @"\??\C:",
        };

        Assert.Equal(["C:"], FileTargetNormalizer.BuildVolumeMap(targets.GetValueOrDefault).Values);
    }

    // --------------------------------------------------------------- alerts

    [Fact]
    public void DriveThatIsNotMonitored_RaisesNoDriveAlerts()
    {
        MonitorRepository repo = CreateRepo();
        var engine = new AlertEngine(repo);
        DiskInfo ssd = Drive(0, "A");
        ssd.WearPercent = 95;
        repo.AddDiskSamples([new DiskSample { TimestampUtc = Now.AddMinutes(-30), DiskId = "0", WriteBytes = 500_000_000_000 }]);
        DiskControllerErrorSummary[] errors =
        [
            new() { DiskId = "0", DevicePath = @"\Device\Harddisk0\DR0", Count = 50, FirstUtc = Now.AddDays(-1), LatestUtc = Now },
        ];

        var leftOut = new AppConfig { DiskMonitoring = { ["0"] = false } };
        Assert.Empty(engine.Evaluate([ssd], leftOut, Now));
        Assert.Empty(engine.EvaluateControllerErrors([ssd], errors, leftOut, Now));

        // The same drive raises both kinds once it is monitored.
        var monitored = new AppConfig();
        Assert.NotEmpty(engine.Evaluate([ssd], monitored, Now));
        Assert.NotEmpty(engine.EvaluateControllerErrors([ssd], errors, monitored, Now));
    }

    // ------------------------------------------------------ per-process I/O

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EtwReader_LeavesIgnoredVolumesOutOfProcessAndFileTotals(bool trackFiles)
    {
        using var reader = new EtwProcessIoReader(() => { }, () => { });
        reader.ConfigureFileTargets(trackFiles, trackingLimit: 100);
        // The kernel names files by letter or by volume device.
        (string device, string letter) = FileTargetNormalizer.BuildVolumeMap().First();
        reader.IgnoreVolumes([letter.ToLowerInvariant()]);

        reader.Record("backup", 1234, letter + @"\archive.zip", 5_000_000, isWrite: true);
        reader.Record("backup", 1234, device + @"\archive.zip", 5_000_000, isWrite: false);
        reader.Record("backup", 1234, @"\Device\NoSuchVolume\index.db", 1_000_000, isWrite: true);

        Assert.Equal((0L, 1_000_000L), Assert.Single(reader.SampleDeltas()).Value);
        Assert.Equal(trackFiles ? [@"\Device\NoSuchVolume\index.db"] : [], reader.SampleFileTargetDeltas().Select(file => file.Path));

        reader.IgnoreVolumes([]);
        reader.Record("backup", 1234, letter + @"\archive.zip", 5_000_000, isWrite: true);
        Assert.Equal((0L, 5_000_000L), Assert.Single(reader.SampleDeltas()).Value);
    }

    [Fact]
    public void EtwReader_LooksUpAVolumeMountedAfterItReadTheMap()
    {
        const string windows = @"\Device\HarddiskVolume3", mounted = @"\Device\HarddiskVolume9", noLetter = @"\Device\HarddiskVolume1";
        var volumes = new Dictionary<string, string> { [windows] = "C:" };
        DateTime now = Now;
        int reads = 0;
        using var reader = new EtwProcessIoReader(() => { }, () => { })
        {
            UtcNow = () => now,
            ReadVolumeMap = () => { reads++; return new(volumes, StringComparer.OrdinalIgnoreCase); },
        };
        reader.IgnoreVolumes(["V:"]);
        void WriteTo(string device) => reader.Record("backup", 1234, device + @"\file.bin", 1_000_000, isWrite: true);

        WriteTo(windows);
        volumes[mounted] = "V:";
        now = now.AddSeconds(4);
        WriteTo(mounted);
        Assert.Equal((0L, 2_000_000L), Assert.Single(reader.SampleDeltas()).Value);

        // The map is read again for a volume it lacks, though not within five seconds of the last time.
        now = now.AddSeconds(2);
        WriteTo(mounted);
        Assert.Empty(reader.SampleDeltas());
        Assert.Equal(2, reads);

        // So a volume without a letter does not cause a look-up for every event.
        for (int i = 0; i < 100; i++)
            WriteTo(noLetter);
        Assert.Equal(2, reads);

        // While every volume is known, the map is kept for five minutes.
        now = now.AddMinutes(4);
        WriteTo(windows);
        Assert.Equal(2, reads);
        now = now.AddMinutes(2);
        WriteTo(windows);
        Assert.Equal(3, reads);
    }
}
