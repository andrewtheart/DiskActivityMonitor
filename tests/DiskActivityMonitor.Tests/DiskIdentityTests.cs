using DiskActivityMonitor.Core.Collection;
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
    public void DifferentDriveAtAReusedNumber_GetsItsOwnHistoryCountersAndSettings(long? replacementLifetime)
    {
        var repo = CreateRepo();
        var original = Assert.Single(repo.RegisterDetectedDisks(
            [Detected(0, "eui.AAAA", "SERIAL-A", "SSD A", lifetimeWritten: 250 * TB)], Now).Attached);
        Assert.Equal("0", original.DiskId);
        repo.AddDiskSamples([new DiskSample { TimestampUtc = Now, DiskId = "0", WriteBytes = 7_000 }]);

        var replacement = Assert.Single(repo.RegisterDetectedDisks(
            [Detected(0, "eui.BBBB", "SERIAL-B", "SSD B", lifetimeWritten: replacementLifetime)], Now.AddMinutes(5)).Attached);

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

        // Per-drive settings are keyed by the persistent id, so drive A's rating, range and alert
        // profile no longer apply at disk 0.
        var config = new AppConfig { DefaultSsdTbw = 150, DefaultSsdTbwUpper = null };
        config.DiskTbwRatings["0"] = 600;
        config.DiskTbwRatingsUpper["0"] = 900;
        config.DiskEnduranceAlertOverrides["0"] = new EnduranceAlertThreshold { RemainingPercent = 42 };
        Assert.Equal(150, config.EffectiveTbw(replacement.DiskId));
        Assert.Null(config.EffectiveTbwUpper(replacement.DiskId));
        Assert.NotEqual(42, config.EffectiveEnduranceAlert(replacement.DiskId).RemainingPercent);
        Assert.Equal(42, config.EffectiveEnduranceAlert(departed.DiskId).RemainingPercent);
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
            [Detected(0, "eui.BBBB", "SERIAL-B", "SSD B"), Detected(1, "eui.AAAA", "SERIAL-A", "SSD A")], Now.AddMinutes(5)).Attached;

        Assert.Equal(["1", "0"], swapped.Select(disk => disk.DiskId).ToArray());
        Assert.Equal([0, 1], swapped.Select(disk => disk.DeviceNumber!.Value).ToArray());
        Assert.Equal(9 * TB, Row(repo, "0").LifetimeBytesWritten);
        Assert.Equal(100, repo.GetDiskTotals("0", Now.AddHours(-1), Now.AddHours(1)).Write);
        Assert.Equal(200, repo.GetDiskTotals("1", Now.AddHours(-1), Now.AddHours(1)).Write);
    }

    [Fact]
    public void DriveWithASerialButNoUniqueId_KeepsItsIdWhenRenumbered()
    {
        var repo = CreateRepo();
        repo.RegisterDetectedDisks([Detected(0, "eui.AAAA", "SERIAL-A"), Detected(1, "", "SERIAL-B", "USB disk")], Now);

        var moved = repo.RegisterDetectedDisks(
            [Detected(0, "eui.AAAA", "SERIAL-A"), Detected(3, "", "SERIAL-B", "USB disk")], Now.AddMinutes(5)).Attached;

        Assert.Equal(["0", "1"], moved.Select(disk => disk.DiskId).ToArray());
        Assert.Equal(3, Row(repo, "1").DeviceNumber);
    }

    [Fact]
    public void ScanWithoutStorageMetadata_KeepsTheBindingStoredIdentityAndCounters()
    {
        var repo = CreateRepo();
        repo.RegisterDetectedDisks([Detected(0, "eui.AAAA", "SERIAL-A", "SSD A", lifetimeWritten: 250 * TB, volumes: "C:")], Now);

        // The Windows storage query failed while the counter instance stayed "0 C:". The direct NVMe
        // read still answered, possibly for another drive, so its totals must not reach this row.
        var during = repo.RegisterDetectedDisks(
            [Detected(0, "", "", metadata: false, lifetimeWritten: 5 * TB, volumes: "C:")], Now.AddMinutes(5));
        var disk = Assert.Single(during.Attached);

        Assert.Empty(during.UntrustedDiskIds);
        Assert.Equal("0", disk.DiskId);
        Assert.Equal("SSD A", disk.FriendlyName);
        Assert.Equal(DiskMediaType.Ssd, disk.MediaType);
        Assert.Equal("SERIAL-A", disk.SerialNumber);
        Assert.Equal(2 * TB, disk.SizeBytes);
        Assert.Equal("eui.AAAA", disk.UniqueId);
        Assert.Equal(250 * TB, disk.LifetimeBytesWritten);

        // Because the outage kept drive A's identity, a different drive found later is still told apart,
        // and A's lifetime total survives.
        var later = Assert.Single(repo.RegisterDetectedDisks(
            [Detected(0, "eui.BBBB", "SERIAL-B", "SSD B", lifetimeWritten: 5 * TB, volumes: "C:")], Now.AddMinutes(10)).Attached);
        Assert.NotEqual("0", later.DiskId);
        Assert.Equal(250 * TB, Row(repo, "0").LifetimeBytesWritten);
    }

    [Fact]
    public void ScanWithoutStorageMetadata_DistrustsSamplesWhenTheCounterInstanceChanged()
    {
        var repo = CreateRepo();
        repo.RegisterDetectedDisks([Detected(2, "usb.AAAA", "SERIAL-A", "USB A", volumes: "E:")], Now);

        var during = repo.RegisterDetectedDisks([Detected(2, "", "", metadata: false, volumes: "F:")], Now.AddMinutes(5));

        Assert.Equal("2", Assert.Single(during.Attached).DiskId);
        Assert.Equal(["2"], during.UntrustedDiskIds.ToArray());
    }

    [Fact]
    public void PartialStorageMetadata_KeepsTheStoredSerialAndSizeThatTellDrivesApart()
    {
        var repo = CreateRepo();
        repo.RegisterDetectedDisks([Detected(1, "", "SERIAL-A", "USB disk", size: 500, lifetimeWritten: 3 * TB)], Now);

        // Windows answered but left the serial and size blank this time.
        repo.RegisterDetectedDisks([Detected(1, "", "", "USB disk", size: 0)], Now.AddMinutes(5));
        Assert.Equal("SERIAL-A", Row(repo, "1").SerialNumber);
        Assert.Equal(500, Row(repo, "1").SizeBytes);

        // So a different drive of the same size at that number is still recognised as different.
        var other = Assert.Single(repo.RegisterDetectedDisks(
            [Detected(1, "usb.BBBB", "SERIAL-B", "USB disk", size: 500)], Now.AddMinutes(10)).Attached);
        Assert.NotEqual("1", other.DiskId);
        Assert.Equal(3 * TB, Row(repo, "1").LifetimeBytesWritten);
    }

    [Fact]
    public void UniqueIdSeenOnTwoDrives_IsNotTrustedAgainWhenOneLeaves()
    {
        // A alone, then A and B behind enclosures reporting the same id, then B alone.
        var repo = CreateRepo();
        repo.RegisterDetectedDisks([Detected(0, "bridge-id", "SERIAL-A", "Disk A", lifetimeWritten: 250 * TB)], Now);
        var both = repo.RegisterDetectedDisks(
            [Detected(0, "bridge-id", "SERIAL-A", "Disk A"), Detected(1, "bridge-id", "SERIAL-B", "Disk B")], Now.AddMinutes(5)).Attached;
        Assert.Equal(2, both.Select(disk => disk.DiskId).Distinct().Count());
        Assert.All(both, disk => Assert.Equal("", disk.UniqueId));
        string bId = both.Single(disk => disk.SerialNumber == "SERIAL-B").DiskId;

        var alone = Assert.Single(repo.RegisterDetectedDisks(
            [Detected(0, "bridge-id", "SERIAL-B", "Disk B", lifetimeWritten: 1 * TB)], Now.AddMinutes(10)).Attached);

        Assert.Equal(bId, alone.DiskId);
        Assert.False(Row(repo, "0").IsAttached);
        Assert.Equal(250 * TB, Row(repo, "0").LifetimeBytesWritten);
    }

    [Fact]
    public void UniqueIdMatch_WithADifferentSerial_IsAnotherDrive()
    {
        var repo = CreateRepo();
        repo.RegisterDetectedDisks([Detected(0, "bridge-id", "SERIAL-A", "Disk A")], Now);

        var other = Assert.Single(repo.RegisterDetectedDisks([Detected(0, "bridge-id", "SERIAL-B", "Disk B")], Now.AddMinutes(5)).Attached);

        Assert.NotEqual("0", other.DiskId);
    }

    [Fact]
    public void SharedSerial_DoesNotLetANewDriveTakeAnAttachedDrivesLegacyRow()
    {
        CreateLegacyDatabase("INSERT INTO disks VALUES('1', '1 E:', 'USB disk', 'E:', 4, 500, 'BRIDGE-SERIAL', 1, 1, NULL, 9000, NULL);");
        var repo = CreateRepo();

        // New drive B at 0 is enumerated before existing drive A at 1; both bridges report one serial.
        var attached = repo.RegisterDetectedDisks([
            Detected(0, "usb.BBBB", "BRIDGE-SERIAL", "USB disk", size: 500),
            Detected(1, "usb.AAAA", "BRIDGE-SERIAL", "USB disk", size: 500),
        ], Now).Attached;

        Assert.Equal(["0", "1"], attached.Select(disk => disk.DiskId).ToArray());
        Assert.Equal(9000, Row(repo, "1").LifetimeBytesWritten);
        Assert.Equal("usb.AAAA", Row(repo, "1").UniqueId);
    }

    [Fact]
    public void LegacyRowWithoutSerial_IsNotAdoptedByADifferentModel()
    {
        CreateLegacyDatabase("INSERT INTO disks VALUES('2', '2 F:', 'Old SSD 512', 'F:', 4, 512000000000, '', 1, 1, NULL, 40000, NULL);");
        var repo = CreateRepo();

        var attached = Assert.Single(repo.RegisterDetectedDisks(
            [Detected(2, "naa.HDD", "", "Spinning HDD 512", size: 512_000_000_000, volumes: "F:")], Now).Attached);

        Assert.NotEqual("2", attached.DiskId);
        Assert.Equal(40000, Row(repo, "2").LifetimeBytesWritten);
    }

    [Fact]
    public void LegacyRows_AreBoundByBackfilledNumberThenAdoptedBySerialOrNumber()
    {
        CreateLegacyDatabase("""
            INSERT INTO disks VALUES('0', '0 C:', 'SSD A', 'C:', 4, 2000000000000, 'SERIAL-A', 1, 1, NULL, 9000, NULL);
            INSERT INTO disks VALUES('1', '1 D:', 'SSD B', 'D:', 4, 2000000000000, 'SERIAL-B', 1, 1, NULL, NULL, NULL);
            INSERT INTO disks VALUES('2', '2 E:', 'USB stick', 'E:', 0, 0, '', 1, 1, NULL, NULL, NULL);
            INSERT INTO disks VALUES('3', '3 F:', 'Old HDD', 'F:', 3, 1000000000000, 'SERIAL-OLD', 1, 1, NULL, NULL, NULL);
            """);

        var repo = CreateRepo();
        // Until the collector scans, the rows mean what they always meant.
        Assert.Equal([0, 1, 2, 3], repo.GetDisks().Select(disk => disk.DeviceNumber!.Value).ToArray());

        var attached = repo.RegisterDetectedDisks([
            Detected(0, "eui.BBBB", "SERIAL-B", "SSD B"),               // moved from 1 to 0: adopted by serial
            Detected(1, "eui.AAAA", "SERIAL-A", "SSD A"),               // moved from 0 to 1: adopted by serial
            Detected(2, "usb.CCCC", "SERIAL-C", "USB stick", size: 64_000_000_000), // nothing contradicts row 2
            Detected(3, "naa.DDDD", "SERIAL-NEW", "New HDD", size: 1 * TB),        // serial differs: a new drive
        ], Now).Attached;

        Assert.Equal(["1", "0", "2", "4"], attached.Select(disk => disk.DiskId).ToArray());
        Assert.Equal(9000, Row(repo, "0").LifetimeBytesWritten);
        Assert.Equal("eui.AAAA", Row(repo, "0").UniqueId);
        Assert.Equal("usb.CCCC", Row(repo, "2").UniqueId);
        Assert.False(Row(repo, "3").IsAttached);
        Assert.Equal("Old HDD", Row(repo, "3").FriendlyName);
    }

    [Fact]
    public async Task EnsureSchema_WaitsForAnotherProcessMidUpgradeInsteadOfAddingTheColumnTwice()
    {
        CreateLegacyDatabase("INSERT INTO disks VALUES('0', '0 C:', 'SSD A', 'C:', 4, 1, 'SERIAL-A', 1, 1, NULL, NULL, NULL);");
        CreateRepo();
        using (var conn = new SqliteConnection($"Data Source={_dbPath};Pooling=False"))
        {
            conn.Open();
            using var drop = conn.CreateCommand();
            drop.CommandText = "ALTER TABLE disks DROP COLUMN unique_id; ALTER TABLE disks DROP COLUMN device_number;";
            drop.ExecuteNonQuery();
        }

        // Another process is part-way through the same upgrade and holds the write lock.
        using var other = new SqliteConnection($"Data Source={_dbPath};Pooling=False");
        other.Open();
        using (var begin = other.CreateCommand())
        {
            begin.CommandText = "BEGIN IMMEDIATE; ALTER TABLE disks ADD COLUMN unique_id TEXT;";
            begin.ExecuteNonQuery();
        }

        var upgrade = Task.Run(() => new MonitorRepository(_dbPath).EnsureSchema());
        await Task.Delay(500);
        using (var commit = other.CreateCommand())
        {
            commit.CommandText = "COMMIT;";
            commit.ExecuteNonQuery();
        }

        await upgrade;
        Assert.Equal(0, Assert.Single(new MonitorRepository(_dbPath).GetDisks()).DeviceNumber);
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

        Assert.Equal(["8", "3"], assignments.Select(assignment => assignment.DiskId).ToArray());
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

    [Fact]
    public void LocalDiskNumbersByPath_UsesTheNodeLocalNumberAndDropsAmbiguousDisks()
    {
        // DeviceId plays no part: disk number 0 is the physical disk the local association names.
        var associations = new List<(long DiskNumber, string PhysicalDisk)>
        {
            (0, "MSFT_PhysicalDisk.ObjectId=\"{b}\""),
            (1, "MSFT_PhysicalDisk.ObjectId=\"{a}\""),
            (1, "MSFT_PhysicalDisk.ObjectId=\"{a}\""),  // a second path to the same disk (MPIO)
            (2, "MSFT_PhysicalDisk.ObjectId=\"{c}\""),
            (2, "MSFT_PhysicalDisk.ObjectId=\"{d}\""),  // two disks claim number 2
            (3, "MSFT_PhysicalDisk.ObjectId=\"{e}\""),
            (4, "MSFT_PhysicalDisk.ObjectId=\"{e}\""),  // one disk claims two numbers
        };

        var map = DiskDetector.LocalDiskNumbersByPath(associations, [0, 1, 2, 3, 4, 5]);

        Assert.Equal(2, map.Count);
        Assert.Equal(0, map["MSFT_PhysicalDisk.ObjectId=\"{B}\""]);
        Assert.Equal(1, map["MSFT_PhysicalDisk.ObjectId=\"{a}\""]);
    }

    private void CreateLegacyDatabase(string inserts)
    {
        using var conn = new SqliteConnection($"Data Source={_dbPath};Pooling=False");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE disks(
                disk_id TEXT PRIMARY KEY, instance_name TEXT, friendly_name TEXT, volumes TEXT,
                media_type INTEGER, size_bytes INTEGER, serial TEXT, first_seen_utc INTEGER,
                last_seen_utc INTEGER, wear_percent INTEGER, life_write_bytes INTEGER, life_read_bytes INTEGER);
            """ + inserts;
        cmd.ExecuteNonQuery();
    }
}
