using DiskActivityMonitor.Core.Models;

namespace DiskActivityMonitor.Tests;

public class DiskInfoTests
{
    [Fact]
    public void IsSsd_SsdMediaType_ReturnsTrue()
    {
        var disk = new DiskInfo { DiskId = "0", InstanceName = "0 C:", MediaType = DiskMediaType.Ssd };
        Assert.True(disk.IsSsd);
    }

    [Fact]
    public void IsSsd_ScmMediaType_ReturnsTrue()
    {
        var disk = new DiskInfo { DiskId = "0", InstanceName = "0 C:", MediaType = DiskMediaType.Scm };
        Assert.True(disk.IsSsd);
    }

    [Fact]
    public void IsSsd_HddMediaType_ReturnsFalse()
    {
        var disk = new DiskInfo { DiskId = "0", InstanceName = "0 C:", MediaType = DiskMediaType.Hdd };
        Assert.False(disk.IsSsd);
    }

    [Fact]
    public void IsSsd_UnknownMediaType_ReturnsFalse()
    {
        var disk = new DiskInfo { DiskId = "0", InstanceName = "0 C:", MediaType = DiskMediaType.Unknown };
        Assert.False(disk.IsSsd);
    }

    [Fact]
    public void DisplayName_WithVolumesAndFriendlyName_ShowsBoth()
    {
        var disk = new DiskInfo { DiskId = "0", InstanceName = "0 C:", FriendlyName = "Samsung 990 PRO", Volumes = "C:" };
        Assert.Equal("C:  (Samsung 990 PRO)", disk.DisplayName);
    }

    [Fact]
    public void DisplayName_NoVolumes_ShowsFriendlyName()
    {
        var disk = new DiskInfo { DiskId = "0", InstanceName = "0 C:", FriendlyName = "Samsung 990 PRO", Volumes = "" };
        Assert.Equal("Samsung 990 PRO", disk.DisplayName);
    }

    [Fact]
    public void DisplayName_NoFriendlyName_NoVolumes_ShowsDiskId()
    {
        var disk = new DiskInfo { DiskId = "2", InstanceName = "2", FriendlyName = "", Volumes = "" };
        Assert.Equal("Disk 2", disk.DisplayName);
    }

    [Fact]
    public void DisplayName_WithVolumes_NoFriendlyName_ShowsVolumesAndDiskId()
    {
        var disk = new DiskInfo { DiskId = "0", InstanceName = "0 C: D:", FriendlyName = "", Volumes = "C: D:" };
        Assert.Equal("C: D:  (Disk 0)", disk.DisplayName);
    }

    [Fact]
    public void DisplayName_UsesTheCurrentWindowsDiskNumberNotThePersistentId()
    {
        Assert.Equal("Disk 2", new DiskInfo { DiskId = "5", InstanceName = "2", DeviceNumber = 2 }.DisplayName);
        Assert.Equal("Disk 5", new DiskInfo { DiskId = "5", InstanceName = "" }.DisplayName);
    }

    [Fact]
    public void PickPrimary_PrefersAttachedDrivesThenSsds()
    {
        var departedSsd = new DiskInfo { DiskId = "0", InstanceName = "", MediaType = DiskMediaType.Ssd };
        var attachedHdd = new DiskInfo { DiskId = "1", InstanceName = "", MediaType = DiskMediaType.Hdd, DeviceNumber = 0 };
        var attachedSsd = new DiskInfo { DiskId = "2", InstanceName = "", MediaType = DiskMediaType.Ssd, DeviceNumber = 1 };

        Assert.Same(attachedSsd, DiskInfo.PickPrimary([departedSsd, attachedHdd, attachedSsd]));
        Assert.Same(attachedHdd, DiskInfo.PickPrimary([departedSsd, attachedHdd]));
        Assert.Same(departedSsd, DiskInfo.PickPrimary([departedSsd]));
        Assert.Null(DiskInfo.PickPrimary([]));
    }
}
