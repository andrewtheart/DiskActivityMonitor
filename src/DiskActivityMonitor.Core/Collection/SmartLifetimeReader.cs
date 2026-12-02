using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace DiskActivityMonitor.Core.Collection;

/// <summary>
/// Reads a drive's own lifetime host-write/read totals straight from the device, the same data
/// that SSD endurance (TBW) is measured against. Unlike the OS performance counters, these
/// figures are cumulative over the drive's entire life and survive reboots and OS reinstalls.
///
/// Two native, dependency-free paths are used (no smartctl required):
///  - NVMe: the SMART/Health Information log (log page 0x02) via IOCTL_STORAGE_QUERY_PROPERTY,
///    reading "Data Units Written/Read" (each unit = 512,000 bytes) and "Percentage Used".
///  - ATA/SATA: SMART READ DATA via IOCTL_ATA_PASS_THROUGH, reading attribute 241 "Total LBAs
///    Written" and 242 "Total LBAs Read" (each LBA = 512 bytes).
///
/// All failures are swallowed and surfaced as <c>null</c>; the NVMe query works unelevated, while
/// the ATA pass-through generally needs the caller (the collector service) to be elevated.
/// </summary>
public static class SmartLifetimeReader
{
    /// <summary>
    /// Health and lifetime values reported directly by a drive. The extended fields are populated
    /// by NVMe SMART/Health log page 0x02; ATA 241/242 reads expose only lifetime bytes, and
    /// <see cref="FromAtaAttributes"/> marks them: they are read as 512-byte LBAs, but some vendors
    /// count other units, so the repository checks them against the writes it recorded itself.
    /// </summary>
    public readonly record struct SmartLifetime(
        long BytesWritten,
        long BytesRead,
        int? PercentUsed,
        int? TemperatureC = null,
        int? AvailableSparePercent = null,
        int? CriticalWarning = null,
        long? PowerOnHours = null,
        long? UnsafeShutdowns = null,
        long? MediaErrors = null,
        bool FromAtaAttributes = false);

    private const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x002d1400;
    private const uint IOCTL_ATA_PASS_THROUGH = 0x0004d02c;
    private const int StorageDeviceProtocolSpecificProperty = 50;
    private const int PropertyStandardQuery = 0;
    private const int ProtocolTypeNvme = 3;
    private const int NVMeDataTypeLogPage = 2;

    private const uint GENERIC_READ = 0x80000000;
    private const uint GENERIC_WRITE = 0x40000000;
    private const uint FILE_SHARE_READ = 1;
    private const uint FILE_SHARE_WRITE = 2;
    private const uint OPEN_EXISTING = 3;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(IntPtr h, uint code, IntPtr inBuf, uint inSize, IntPtr outBuf, uint outSize, out uint ret, IntPtr ov);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr h);

    private static readonly IntPtr InvalidHandle = new(-1);

    /// <summary>
    /// Reads lifetime totals for <c>\\.\PhysicalDrive{driveNumber}</c>, or null if the drive does
    /// not expose them. The NVMe health query uses a zero-access handle and is always safe. The ATA
    /// pass-through requires a raw read/write disk handle, which Windows Controlled Folder Access
    /// blocks (and pops a user notification for) on USB / virtual / removable disks; it is therefore
    /// only attempted when <paramref name="allowAtaPassthrough"/> is set for a genuine internal
    /// ATA/SATA drive. Those other buses do not expose the ATA 241/242 attributes anyway.
    /// </summary>
    public static SmartLifetime? Read(int driveNumber, bool allowAtaPassthrough = false)
    {
        string path = $"\\\\.\\PhysicalDrive{driveNumber}";
        try
        {
            var nvme = ReadNvme(path);
            if (nvme is not null) return nvme;
            return allowAtaPassthrough ? ReadAta(path) : null;
        }
        catch
        {
            return null;
        }
    }

    // ---------------------------------------------------------------- NVMe

    private static SmartLifetime? ReadNvme(string path)
    {
        // A zero-access handle is enough for the query IOCTL and, unlike a read/write handle, does
        // not trip Controlled Folder Access, so we never escalate the requested access here.
        IntPtr h = CreateFileW(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
        if (h == InvalidHandle) return null;

        try
        {
            const int header = 8;   // STORAGE_PROPERTY_QUERY: PropertyId(4) + QueryType(4)
            const int pspd = 40;    // STORAGE_PROTOCOL_SPECIFIC_DATA
            const int logLen = 512; // NVMe SMART/Health log
            int total = header + pspd + logLen;
            IntPtr buf = Marshal.AllocHGlobal(total);
            try
            {
                for (int i = 0; i < total; i++) Marshal.WriteByte(buf, i, 0);
                Marshal.WriteInt32(buf, 0, StorageDeviceProtocolSpecificProperty);
                Marshal.WriteInt32(buf, 4, PropertyStandardQuery);
                int p = header;
                Marshal.WriteInt32(buf, p + 0, ProtocolTypeNvme);
                Marshal.WriteInt32(buf, p + 4, NVMeDataTypeLogPage);
                Marshal.WriteInt32(buf, p + 8, 0x02); // health/SMART log page
                Marshal.WriteInt32(buf, p + 12, 0);
                Marshal.WriteInt32(buf, p + 16, pspd); // ProtocolDataOffset
                Marshal.WriteInt32(buf, p + 20, logLen);

                if (!DeviceIoControl(h, IOCTL_STORAGE_QUERY_PROPERTY, buf, (uint)total, buf, (uint)total, out _, IntPtr.Zero))
                    return null;

                int dataOffset = Marshal.ReadInt32(buf, p + 16);
                int logStart = p + dataOffset;
                if (logStart + 64 > total) return null;

                var log = new byte[logLen];
                Marshal.Copy(IntPtr.Add(buf, logStart), log, 0, logLen);
                return ParseNvmeHealthLog(log);
            }
            finally { Marshal.FreeHGlobal(buf); }
        }
        catch { return null; }
        finally { CloseHandle(h); }
    }

    /// <summary>Decodes the 512-byte NVMe SMART/Health Information log page (0x02).</summary>
    public static SmartLifetime? ParseNvmeHealthLog(ReadOnlySpan<byte> log)
    {
        if (log.Length < 168) return null;

        ulong unitsRead = BinaryPrimitives.ReadUInt64LittleEndian(log[32..40]);
        ulong unitsWritten = BinaryPrimitives.ReadUInt64LittleEndian(log[48..56]);

        int kelvin = BinaryPrimitives.ReadUInt16LittleEndian(log[1..3]);
        int? temperature = kelvin is > 200 and < 500 ? kelvin - 273 : null;
        int used = log[5];
        int spare = log[3];
        // Only a page with no populated byte is empty; zero I/O counters alone must not discard health fields.
        if (log.IndexOfAnyExcept((byte)0) < 0)
            return null;

        return new SmartLifetime(
            SaturatingBytes(unitsWritten),
            SaturatingBytes(unitsRead),
            used,
            temperature,
            spare <= 100 ? spare : null,
            log[0],
            SaturatingInt64(BinaryPrimitives.ReadUInt64LittleEndian(log[128..136])),
            SaturatingInt64(BinaryPrimitives.ReadUInt64LittleEndian(log[144..152])),
            SaturatingInt64(BinaryPrimitives.ReadUInt64LittleEndian(log[160..168])));
    }

    private static long SaturatingBytes(ulong units)
        => units > (ulong)long.MaxValue / 512000UL ? long.MaxValue : (long)(units * 512000UL);

    private static long SaturatingInt64(ulong value) => value > long.MaxValue ? long.MaxValue : (long)value;

    // ---------------------------------------------------------------- ATA / SATA

    /// <summary>
    /// Byte layout of the Windows SDK <c>ATA_PASS_THROUGH_EX</c> structure for a process whose
    /// pointers are <see cref="PointerSize"/> bytes wide:
    /// <code>
    /// USHORT Length; USHORT AtaFlags; UCHAR PathId, TargetId, Lun, ReservedAsUchar;
    /// ULONG DataTransferLength; ULONG TimeOutValue; ULONG ReservedAsUlong;
    /// ULONG_PTR DataBufferOffset; UCHAR PreviousTaskFile[8]; UCHAR CurrentTaskFile[8];
    /// </code>
    /// <c>DataBufferOffset</c> is pointer-sized and aligned to its size, so the structure is 48
    /// bytes in a 64-bit process and 40 in a 32-bit one. Windows reads a 32-bit (WOW64) caller's
    /// request with the 32-bit layout, so the layout follows the process, not the OS.
    /// </summary>
    internal readonly record struct AtaPassThroughLayout(int PointerSize)
    {
        public int LengthOffset => 0;
        public int AtaFlagsOffset => 2;
        public int DataTransferLengthOffset => 8;
        public int TimeOutValueOffset => 12;

        public int DataBufferOffsetOffset => PointerSize == 8 ? 24 : 20;
        public int PreviousTaskFileOffset => DataBufferOffsetOffset + PointerSize;
        public int CurrentTaskFileOffset => PreviousTaskFileOffset + AtaTaskFileLength;
        public int Size => CurrentTaskFileOffset + AtaTaskFileLength;

        /// <summary>The layout for the running process.</summary>
        public static AtaPassThroughLayout Current => new(IntPtr.Size);
    }

    private const int AtaTaskFileLength = 8;
    private const ushort ATA_FLAGS_DATA_IN = 0x02;
    private const int SMART_DATA_LEN = 512;
    private const uint AtaTimeoutSeconds = 10;
    private const byte AtaStatusError = 0x01;

    // IDEREGS order within a task file: Features, SectorCount, SectorNumber (LBA low),
    // CylLow (LBA mid), CylHigh (LBA high), DriveHead (device), Command on input / Status on output.
    private const int TaskFileFeatures = 0;
    private const int TaskFileSectorCount = 1;
    private const int TaskFileLbaMid = 3;
    private const int TaskFileLbaHigh = 4;
    private const int TaskFileCommandOrStatus = 6;

    /// <summary>
    /// Builds an <c>IOCTL_ATA_PASS_THROUGH</c> SMART READ DATA request: an <c>ATA_PASS_THROUGH_EX</c>
    /// laid out for <paramref name="layout"/>, followed directly by the 512-byte data buffer.
    /// </summary>
    internal static byte[] BuildSmartReadDataRequest(AtaPassThroughLayout layout)
    {
        var request = new byte[layout.Size + SMART_DATA_LEN];
        var span = request.AsSpan();
        BinaryPrimitives.WriteUInt16LittleEndian(span[layout.LengthOffset..], (ushort)layout.Size);
        BinaryPrimitives.WriteUInt16LittleEndian(span[layout.AtaFlagsOffset..], ATA_FLAGS_DATA_IN);
        BinaryPrimitives.WriteUInt32LittleEndian(span[layout.DataTransferLengthOffset..], SMART_DATA_LEN);
        BinaryPrimitives.WriteUInt32LittleEndian(span[layout.TimeOutValueOffset..], AtaTimeoutSeconds);
        if (layout.PointerSize == 8)
            BinaryPrimitives.WriteUInt64LittleEndian(span[layout.DataBufferOffsetOffset..], (ulong)layout.Size);
        else
            BinaryPrimitives.WriteUInt32LittleEndian(span[layout.DataBufferOffsetOffset..], (uint)layout.Size);

        var taskFile = span.Slice(layout.CurrentTaskFileOffset, AtaTaskFileLength);
        taskFile[TaskFileFeatures] = 0xD0;        // SMART READ DATA
        taskFile[TaskFileSectorCount] = 0x01;
        taskFile[TaskFileLbaMid] = 0x4F;          // SMART signature
        taskFile[TaskFileLbaHigh] = 0xC2;
        taskFile[TaskFileCommandOrStatus] = 0xB0; // SMART
        return request;
    }

    /// <summary>
    /// Decodes the buffer a SMART READ DATA request returns: the structure with the device's output
    /// registers, then the data at the offset the request set. A set error bit in the returned
    /// status register means the drive rejected the command, so the data is not read.
    /// </summary>
    internal static SmartLifetime? ParseSmartReadDataResponse(ReadOnlySpan<byte> response, AtaPassThroughLayout layout)
    {
        if (response.Length < layout.Size + SMART_DATA_LEN)
            return null;
        if ((response[layout.CurrentTaskFileOffset + TaskFileCommandOrStatus] & AtaStatusError) != 0)
            return null;
        return ParseAtaSmartData(response.Slice(layout.Size, SMART_DATA_LEN));
    }

    /// <summary>Reads attributes 241 (Total LBAs Written) and 242 (Total LBAs Read) from SMART data.</summary>
    internal static SmartLifetime? ParseAtaSmartData(ReadOnlySpan<byte> data)
    {
        if (data.Length < SMART_DATA_LEN)
            return null;

        long? written = null, read = null;
        // SMART attribute table: 30 entries x 12 bytes, starting 2 bytes into the data block.
        for (int i = 0; i < 30; i++)
        {
            int e = 2 + i * 12;
            int id = data[e];
            if (id == 0) continue;
            long raw = (long)(BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(e + 5, 8)) & 0xFFFFFFFFFFFFUL); // 48-bit raw value
            if (id == 241) written = raw * 512L;
            else if (id == 242) read = raw * 512L;
        }

        if (written is null && read is null) return null;
        return new SmartLifetime(written ?? 0, read ?? 0, null, FromAtaAttributes: true);
    }

    private static SmartLifetime? ReadAta(string path)
    {
        // ATA pass-through needs read/write access (and typically elevation).
        IntPtr h = CreateFileW(path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
        if (h == InvalidHandle) return null;

        try
        {
            var layout = AtaPassThroughLayout.Current;
            byte[] request = BuildSmartReadDataRequest(layout);
            IntPtr buf = Marshal.AllocHGlobal(request.Length);
            try
            {
                Marshal.Copy(request, 0, buf, request.Length);
                if (!DeviceIoControl(h, IOCTL_ATA_PASS_THROUGH, buf, (uint)request.Length, buf, (uint)request.Length, out _, IntPtr.Zero))
                    return null;

                var response = new byte[request.Length];
                Marshal.Copy(buf, response, 0, response.Length);
                return ParseSmartReadDataResponse(response, layout);
            }
            finally { Marshal.FreeHGlobal(buf); }
        }
        catch { return null; }
        finally { CloseHandle(h); }
    }
}
