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

    [Fact]
    public void PickPrimary_PrefersTheSsdThatHoldsWindows()
    {
        // Issue #6: disk 0 is D: (an SSD here), the Windows SSD C: is disk 1.
        var dataSsd = new DiskInfo { DiskId = "0", InstanceName = "0 D:", Volumes = "D:", MediaType = DiskMediaType.Ssd, DeviceNumber = 0 };
        var systemSsd = new DiskInfo { DiskId = "1", InstanceName = "1 C:", Volumes = "C: R:", MediaType = DiskMediaType.Ssd, DeviceNumber = 1 };
        var systemHdd = new DiskInfo { DiskId = "2", InstanceName = "2 C:", Volumes = "c:", MediaType = DiskMediaType.Hdd, DeviceNumber = 2 };

        Assert.Same(systemSsd, DiskInfo.PickPrimary([dataSsd, systemSsd], systemDrive: "C:"));
        // An SSD still beats a Windows hard disk, and the Windows disk beats other hard disks.
        Assert.Same(dataSsd, DiskInfo.PickPrimary([dataSsd, systemHdd], systemDrive: "C:"));
        var otherHdd = new DiskInfo { DiskId = "3", InstanceName = "3 E:", Volumes = "E:", MediaType = DiskMediaType.Hdd, DeviceNumber = 3 };
        Assert.Same(systemHdd, DiskInfo.PickPrimary([otherHdd, systemHdd], systemDrive: "C:\\"));
    }

    [Fact]
    public void PickPrimary_AChosenDriveWinsOnlyWhileAttached()
    {
        var systemSsd = new DiskInfo { DiskId = "1", InstanceName = "1 C:", Volumes = "C:", MediaType = DiskMediaType.Ssd, DeviceNumber = 1 };
        var chosenHdd = new DiskInfo { DiskId = "4", InstanceName = "4 E:", Volumes = "E:", MediaType = DiskMediaType.Hdd, DeviceNumber = 4 };
        var departed = new DiskInfo { DiskId = "7", InstanceName = "7 F:", Volumes = "F:", MediaType = DiskMediaType.Ssd };

        Assert.Same(chosenHdd, DiskInfo.PickPrimary([systemSsd, chosenHdd], preferredDiskId: "4", systemDrive: "C:"));
        Assert.Same(systemSsd, DiskInfo.PickPrimary([systemSsd, chosenHdd, departed], preferredDiskId: "7", systemDrive: "C:"));
        Assert.Same(systemSsd, DiskInfo.PickPrimary([systemSsd], preferredDiskId: "missing", systemDrive: "C:"));
    }
}
