using System.Runtime.InteropServices;

namespace DiskActivityMonitor.Core.Collection;

/// <summary>
/// Storage-stack properties of <c>\\.\PhysicalDriveN</c> read with
/// <c>IOCTL_STORAGE_QUERY_PROPERTY</c> through a zero-access handle, which needs no elevation and,
/// unlike a read/write handle, never trips Windows Controlled Folder Access.
/// </summary>
public static class StorageProperties
{
    private const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x002d1400;
    private const int StorageDeviceSeekPenaltyProperty = 7;
    private const int PropertyStandardQuery = 0;
    private const uint FILE_SHARE_READ = 1;
    private const uint FILE_SHARE_WRITE = 2;
    private const uint OPEN_EXISTING = 3;
    private static readonly IntPtr InvalidHandle = new(-1);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(IntPtr h, uint code, byte[] inBuf, uint inSize, byte[] outBuf, uint outSize, out uint ret, IntPtr ov);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr h);

    /// <summary>
    /// Whether the device reports a seek penalty (spinning media) - the property Windows itself uses
    /// to tell hard disks from solid-state drives - or null when the device or its driver does not
    /// answer.
    /// </summary>
    public static bool? QueryIncursSeekPenalty(int driveNumber) => QueryIncursSeekPenalty(driveNumber, SendIoctl);

    /// <summary>Opens <paramref name="devicePath"/> and sends one IOCTL; false when either fails.</summary>
    internal delegate bool StorageIoctl(string devicePath, uint ioControlCode, byte[] input, byte[] output, out uint returned);

    internal static bool? QueryIncursSeekPenalty(int driveNumber, StorageIoctl ioctl)
    {
        if (driveNumber < 0)
            return null;
        try
        {
            // STORAGE_PROPERTY_QUERY: PropertyId, QueryType, AdditionalParameters[1] (padded to 12 bytes).
            var query = new byte[12];
            BitConverter.GetBytes(StorageDeviceSeekPenaltyProperty).CopyTo(query, 0);
            BitConverter.GetBytes(PropertyStandardQuery).CopyTo(query, 4);
            var descriptor = new byte[12];
            return ioctl($@"\\.\PhysicalDrive{driveNumber}", IOCTL_STORAGE_QUERY_PROPERTY, query, descriptor, out uint returned)
                ? ParseSeekPenaltyDescriptor(descriptor, returned)
                : null;
        }
        catch
        {
            return null;
        }
    }

    internal static bool SendIoctl(string devicePath, uint ioControlCode, byte[] input, byte[] output, out uint returned)
    {
        returned = 0;
        IntPtr handle = CreateFileW(devicePath, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
        if (handle == InvalidHandle)
            return false;
        try
        {
            return DeviceIoControl(handle, ioControlCode, input, (uint)input.Length, output, (uint)output.Length, out returned, IntPtr.Zero);
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    /// <summary>
    /// Reads DEVICE_SEEK_PENALTY_DESCRIPTOR (Version, Size, BOOLEAN IncursSeekPenalty). A reply too short
    /// to hold the flag is no answer.
    /// </summary>
    internal static bool? ParseSeekPenaltyDescriptor(ReadOnlySpan<byte> descriptor, uint returned)
    {
        if (returned < 9 || descriptor.Length < 9 || BitConverter.ToUInt32(descriptor[4..8]) < 9)
            return null;
        return descriptor[8] != 0;
    }
}
