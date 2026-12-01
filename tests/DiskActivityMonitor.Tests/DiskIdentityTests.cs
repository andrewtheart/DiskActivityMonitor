using DiskActivityMonitor.Core.Configuration;
using DiskActivityMonitor.Core.Data;
using DiskActivityMonitor.Core.Models;
using Microsoft.Data.Sqlite;

namespace DiskActivityMonitor.Tests;

/// <summary>
/// Issue #10: history, lifetime counters and per-drive settings follow the physical drive, not the
/// Windows disk number, which Windows can reassign across reconnects and restarts.
/// </summary>
public sealed class DiskIdentityTests : IDisposable
{
    private const long TB = 1_000_000_000_000;
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"dam_identity_{Guid.NewGuid():N}.db");
    private static readonly DateTime Now = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var file in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(_dbPath) + "*"))
            try { File.Delete(file); } catch { }
    }

    private MonitorRepository CreateRepo()
    {
        var repo = new MonitorRepository(_dbPath);
        repo.EnsureSchema();
        return repo;
    }

    private static DiskInfo Detected(
        int number,
        string uniqueId,
        string serial,
        string name = "Drive",
        long size = 2 * TB,
        long? lifetimeWritten = null,
        bool metadata = true,
        string volumes = "") => new()
    {
        DiskId = number.ToString(),
        InstanceName = $"{number} {volumes}".Trim(),
        DeviceNumber = number,
        UniqueId = metadata ? uniqueId : "",
        SerialNumber = metadata ? serial : "",
        FriendlyName = metadata ? name : "",
        SizeBytes = metadata ? size : 0,
        MediaType = metadata ? DiskMediaType.Ssd : DiskMediaType.Unknown,
        HasStorageMetadata = metadata,
        Volumes = volumes,
        LifetimeBytesWritten = lifetimeWritten,
    };

    private static DiskInfo Row(MonitorRepository repo, string diskId)
        => repo.GetDisks().Single(disk => disk.DiskId == diskId);

    [Theory]
    [InlineData(null)]
    [InlineData(5 * TB)]
    public void DifferentDriveAtAReusedNumber_GetsItsOwnHistoryAndCounters(long? replacementLifetime)
    {
        var repo = CreateRepo();
        var original = Assert.Single(repo.RegisterDetectedDisks(
            [Detected(0, "eui.AAAA", "SERIAL-A", "SSD A", lifetimeWritten: 250 * TB)], Now));
        Assert.Equal("0", original.DiskId);
        repo.AddDiskSamples([new DiskSample { TimestampUtc = Now, DiskId = "0", WriteBytes = 7_000 }]);

        var replacement = Assert.Single(repo.RegisterDetectedDisks(
            [Detected(0, "eui.BBBB", "SERIAL-B", "SSD B", lifetimeWritten: replacementLifetime)], Now.AddMinutes(5)));

        Assert.NotEqual("0", replacement.DiskId);
        Assert.Equal(0, replacement.DeviceNumber);
        Assert.Equal("SSD B", replacement.FriendlyName);
        Assert.Equal(replacementLifetime, replacement.LifetimeBytesWritten);
        Assert.Equal(0, repo.GetDiskTotals(replacement.DiskId, Now.AddHours(-1), Now.AddHours(1)).Write);

        var departed = Row(repo, "0");
        Assert.False(departed.IsAttached);
        Assert.Equal("SSD A", departed.FriendlyName);
        Assert.Equal(250 * TB, departed.LifetimeBytesWritten);
        Assert.Equal(7_000, repo.GetDiskTotals("0", Now.AddHours(-1), Now.AddHours(1)).Write);

        // Per-drive settings are keyed by the persistent id, so drive A's rating no longer applies at disk 0.
        var config = new AppConfig { DefaultSsdTbw = 150 };
        config.DiskTbwRatings["0"] = 600;
        Assert.Equal(150, config.EffectiveTbw(replacement.DiskId));
    }

    [Fact]
    public void SameDriveAtANewNumber_KeepsItsIdHistoryAndCounters()
    {
        var repo = CreateRepo();
        repo.RegisterDetectedDisks(
            [Detected(0, "eui.AAAA", "SERIAL-A", "SSD A", lifetimeWritten: 9 * TB), Detected(1, "eui.BBBB", "SERIAL-B", "SSD B")], Now);
        repo.AddDiskSamples([
            new DiskSample { TimestampUtc = Now, DiskId = "0", WriteBytes = 100 },
            new DiskSample { TimestampUtc = Now, DiskId = "1", WriteBytes = 200 },
        ]);

        // Windows swaps the two numbers; drive A's lifetime read fails this time.
        var swapped = repo.RegisterDetectedDisks(
            [Detected(0, "eui.BBBB", "SERIAL-B", "SSD B"), Detected(1, "eui.AAAA", "SERIAL-A", "SSD A")], Now.AddMinutes(5));

        Assert.Equal(["1", "0"], swapped.Select(disk => disk.DiskId));
        Assert.Equal([0, 1], swapped.Select(disk => disk.DeviceNumber!.Value));
        Assert.Equal(9 * TB, Row(repo, "0").LifetimeBytesWritten);
        Assert.Equal(100, repo.GetDiskTotals("0", Now.AddHours(-1), Now.AddHours(1)).Write);
        Assert.Equal(200, repo.GetDiskTotals("1", Now.AddHours(-1), Now.AddHours(1)).Write);
    }

    [Fact]
    public void ScanWithoutStorageMetadata_KeepsTheBindingAndTheStoredIdentity()
    {
        var repo = CreateRepo();
        repo.RegisterDetectedDisks([Detected(0, "eui.AAAA", "SERIAL-A", "SSD A", lifetimeWritten: 3 * TB)], Now);

        // The Windows storage query failed: nothing is known about the drive at disk 0.
        var during = Assert.Single(repo.RegisterDetectedDisks([Detected(0, "", "", metadata: false)], Now.AddMinutes(5)));

        Assert.Equal("0", during.DiskId);
        Assert.Equal("SSD A", during.FriendlyName);
        Assert.Equal(DiskMediaType.Ssd, during.MediaType);
        Assert.Equal("SERIAL-A", during.SerialNumber);
        Assert.Equal(2 * TB, during.SizeBytes);
        Assert.Equal("eui.AAAA", during.UniqueId);
        Assert.Equal(3 * TB, during.LifetimeBytesWritten);

        // Because the outage kept drive A's identity, a different drive found later is still told apart.
        var later = Assert.Single(repo.RegisterDetectedDisks([Detected(0, "eui.BBBB", "SERIAL-B", "SSD B")], Now.AddMinutes(10)));
        Assert.NotEqual("0", later.DiskId);
    }

    [Fact]
    public void LegacyRows_AreBoundByBackfilledNumberThenAdoptedBySerialOrNumber()
    {
        // A database written before drive identities were stored: rows keyed by the disk number alone.
        using (var conn = new SqliteConnection($"Data Source={_dbPath};Pooling=False"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE disks(
                    disk_id TEXT PRIMARY KEY, instance_name TEXT, friendly_name TEXT, volumes TEXT,
                    media_type INTEGER, size_bytes INTEGER, serial TEXT, first_seen_utc INTEGER,
                    last_seen_utc INTEGER, wear_percent INTEGER, life_write_bytes INTEGER, life_read_bytes INTEGER);
                INSERT INTO disks VALUES('0', '0 C:', 'SSD A', 'C:', 4, 2000000000000, 'SERIAL-A', 1, 1, NULL, 9000, NULL);
                INSERT INTO disks VALUES('1', '1 D:', 'SSD B', 'D:', 4, 2000000000000, 'SERIAL-B', 1, 1, NULL, NULL, NULL);
                INSERT INTO disks VALUES('2', '2 E:', 'USB stick', 'E:', 0, 0, '', 1, 1, NULL, NULL, NULL);
                INSERT INTO disks VALUES('3', '3 F:', 'Old HDD', 'F:', 3, 1000000000000, 'SERIAL-OLD', 1, 1, NULL, NULL, NULL);
                """;
            cmd.ExecuteNonQuery();
        }

        var repo = CreateRepo();
        // Until the collector scans, the rows mean what they always meant.
        Assert.Equal([0, 1, 2, 3], repo.GetDisks().Select(disk => disk.DeviceNumber!.Value));

        var attached = repo.RegisterDetectedDisks([
            Detected(0, "eui.BBBB", "SERIAL-B", "SSD B"),               // moved from 1 to 0: adopted by serial
            Detected(1, "eui.AAAA", "SERIAL-A", "SSD A"),               // moved from 0 to 1: adopted by serial
            Detected(2, "usb.CCCC", "SERIAL-C", "USB stick", size: 64_000_000_000), // nothing contradicts row 2
            Detected(3, "naa.DDDD", "SERIAL-NEW", "New HDD", size: 1 * TB),        // serial differs: a new drive
        ], Now);

        Assert.Equal(["1", "0", "2", "4"], attached.Select(disk => disk.DiskId));
        Assert.Equal(9000, Row(repo, "0").LifetimeBytesWritten);
        Assert.Equal("eui.AAAA", Row(repo, "0").UniqueId);
        Assert.Equal("usb.CCCC", Row(repo, "2").UniqueId);
        Assert.False(Row(repo, "3").IsAttached);
        Assert.Equal("Old HDD", Row(repo, "3").FriendlyName);
    }

    [Fact]
    public void DrivesReportingTheSameUniqueId_NeverShareARowOrClaimTheId()
    {
        var repo = CreateRepo();

        var attached = repo.RegisterDetectedDisks(
            [Detected(0, "bridge-id", "SERIAL-1", "Clone 1"), Detected(1, "bridge-id", "SERIAL-2", "Clone 2")], Now);

        Assert.Equal(2, attached.Select(disk => disk.DiskId).Distinct().Count());
        Assert.All(attached, disk => Assert.Equal("", disk.UniqueId));
    }

    [Fact]
    public void Resolve_NewIdsPreferTheDiskNumberAndNeverReuseARecordedId()
    {
        var known = new[]
        {
            new KnownDisk("0", "eui.OLD0", null, "SERIAL-0", 1, 10),
            new KnownDisk("7", "eui.OLD7", null, "SERIAL-7", 1, 10),
        };

        var assignments = DiskIdentityResolver.Resolve(known, [
            Detected(0, "eui.NEW0", "SERIAL-N0"),
            Detected(3, "eui.NEW3", "SERIAL-N3"),
        ]);

        Assert.Equal(["8", "3"], assignments.Select(assignment => assignment.DiskId));
        Assert.All(assignments, assignment => Assert.True(assignment.IsNew));
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("  ", false)]
    [InlineData("123", false)]
    [InlineData("0000000000000000", false)]
    [InlineData("0000_0000_0000_0000.", false)]
    [InlineData("WX32D25PURX4", true)]
    [InlineData("FD5B_42CE_BC8F_9D54_ACE4_2E00_552F_D5BC.", true)]
    public void IsUsableSerial_RejectsBlanksAndPlaceholders(string serial, bool usable)
        => Assert.Equal(usable, DiskIdentityResolver.IsUsableSerial(serial));

    [Fact]
    public void Resolve_PlaceholderSerialsDoNotMergeDrives()
    {
        // Two different USB bridges both report "000000000000"; the old row was at another number.
        var known = new[] { new KnownDisk("2", null, 2, "000000000000", 500, 10) };

        var assignment = Assert.Single(DiskIdentityResolver.Resolve(known, [Detected(4, "usb.NEW", "000000000000", size: 500)]));

        Assert.True(assignment.IsNew);
        Assert.Equal("4", assignment.DiskId);
    }
}
