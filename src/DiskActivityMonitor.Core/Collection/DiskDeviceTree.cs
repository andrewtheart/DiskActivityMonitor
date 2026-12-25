using System.Runtime.InteropServices;

namespace DiskActivityMonitor.Core.Collection;

/// <summary>
/// Where a disk sits in the Windows Plug and Play device tree. Windows answers from what it already
/// holds in memory - the tree, and each disk's number - so nothing is read from the drive.
/// </summary>
internal static class DiskDeviceTree
{
    private const uint IOCTL_STORAGE_GET_DEVICE_NUMBER = 0x002d1080;
    private static readonly Guid DiskInterfaceClass = new("53f56307-b6bf-11d0-94f2-00a0c91efb8b");
    private static readonly DevPropKey InstanceIdKey = new(new("78c34fc8-104a-4aca-9ea4-524d52996e57"), 256);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct DevPropKey(Guid FormatId, uint PropertyId);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_Interface_List_SizeW(out uint length, in Guid interfaceClass, string? deviceId, uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_Interface_ListW(in Guid interfaceClass, string? deviceId, [Out] char[] list, uint length, uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_Interface_PropertyW(string path, in DevPropKey key, out uint type, [Out] char[] value, ref uint sizeBytes, uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Locate_DevNodeW(out uint device, string instanceId, uint flags);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Get_Parent(out uint parent, uint device, uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_IDW(uint device, [Out] char[] instanceId, uint length, uint flags);

    /// <summary>
    /// True when software, not a device in the computer, presents the disk, as the driver of a RAM disk
    /// or a mounted disk image does. Null when the disk is not in the tree.
    /// </summary>
    public static bool? IsSoftwareDisk(int driveNumber)
    {
        try
        {
            string? disk = DiskInterfaces().FirstOrDefault(path => DiskNumber(path) == driveNumber);
            return disk is null ? null : IsSoftwareDisk(InstanceIdsUpFrom(disk));
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Whether <paramref name="instanceIds"/>, a disk and every device above it, include no hardware:
    /// each bus of a real or virtual machine hangs below an ACPI device, and a driver that Windows starts
    /// on its own hangs directly below the root.
    /// </summary>
    internal static bool? IsSoftwareDisk(IReadOnlyCollection<string> instanceIds)
        => instanceIds.Count == 0 ? null : !instanceIds.Any(id => id.StartsWith("ACPI", StringComparison.OrdinalIgnoreCase));

    private static string[] DiskInterfaces()
    {
        if (CM_Get_Device_Interface_List_SizeW(out uint length, DiskInterfaceClass, null, 0) != 0)
            return [];
        var list = new char[length];
        return CM_Get_Device_Interface_ListW(DiskInterfaceClass, null, list, length, 0) == 0
            ? new string(list).Split('\0', StringSplitOptions.RemoveEmptyEntries)
            : [];
    }

    private static int? DiskNumber(string interfacePath)
    {
        // STORAGE_DEVICE_NUMBER: DeviceType, DeviceNumber, PartitionNumber.
        var number = new byte[12];
        return StorageProperties.SendIoctl(interfacePath, IOCTL_STORAGE_GET_DEVICE_NUMBER, [], number, out uint returned) && returned >= 8
            ? BitConverter.ToInt32(number, 4)
            : null;
    }

    private static List<string> InstanceIdsUpFrom(string interfacePath)
    {
        var ids = new List<string>();
        var id = new char[512];
        uint sizeBytes = (uint)id.Length * sizeof(char);
        if (CM_Get_Device_Interface_PropertyW(interfacePath, InstanceIdKey, out _, id, ref sizeBytes, 0) != 0
            || CM_Locate_DevNodeW(out uint device, Text(id), 0) != 0)
            return ids;
        do
        {
            if (CM_Get_Device_IDW(device, id, (uint)id.Length, 0) == 0)
                ids.Add(Text(id));
        }
        while (CM_Get_Parent(out device, device, 0) == 0);
        return ids;
    }

    private static string Text(char[] buffer) => new(buffer, 0, Array.IndexOf(buffer, '\0'));
}
