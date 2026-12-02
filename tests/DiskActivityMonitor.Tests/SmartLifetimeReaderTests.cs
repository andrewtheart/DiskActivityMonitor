using System.Buffers.Binary;
using System.Runtime.InteropServices;
using DiskActivityMonitor.Core.Collection;

namespace DiskActivityMonitor.Tests;

public class SmartLifetimeReaderTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(167)]
    public void ParseNvmeHealthLog_ShortLog_ReturnsNull(int length)
        => Assert.Null(SmartLifetimeReader.ParseNvmeHealthLog(new byte[length]));

    [Fact]
    public void ParseNvmeHealthLog_UnpopulatedLog_ReturnsNull()
        => Assert.Null(SmartLifetimeReader.ParseNvmeHealthLog(new byte[168]));

    [Fact]
    public void ParseNvmeHealthLog_DecodesAllFields()
    {
        var log = Log(unitsRead: 2, unitsWritten: 3, kelvin: 300, used: 7, spare: 95,
            warning: 3, powerHours: 9, shutdowns: 4, mediaErrors: 2);

        var value = SmartLifetimeReader.ParseNvmeHealthLog(log)!.Value;

        Assert.Equal(1_536_000, value.BytesWritten);
        Assert.Equal(1_024_000, value.BytesRead);
        Assert.Equal(7, value.PercentUsed);
        Assert.Equal(27, value.TemperatureC);
        Assert.Equal(95, value.AvailableSparePercent);
        Assert.Equal(3, value.CriticalWarning);
        Assert.Equal(9, value.PowerOnHours);
        Assert.Equal(4, value.UnsafeShutdowns);
        Assert.Equal(2, value.MediaErrors);
        Assert.False(value.FromAtaAttributes);
    }

    [Theory]
    [InlineData(200, null)]
    [InlineData(201, -72)]
    [InlineData(499, 226)]
    [InlineData(500, null)]
    public void ParseNvmeHealthLog_TemperatureBoundaries(int kelvin, int? expected)
    {
        var value = SmartLifetimeReader.ParseNvmeHealthLog(Log(kelvin: kelvin))!.Value;
        Assert.Equal(expected, value.TemperatureC);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(95)]
    public void ParseNvmeHealthLog_ZeroIoCounters_KeepHealthFields(byte used)
    {
        // Zero data-unit counters alone (new drive, or a bridge that zeroes them) are not an empty page.
        var parsed = SmartLifetimeReader.ParseNvmeHealthLog(Log(unitsRead: 0, unitsWritten: 0, used: used));

        Assert.NotNull(parsed);
        Assert.Equal(used, parsed.Value.PercentUsed);
        Assert.Equal(0, parsed.Value.BytesWritten);
        Assert.Equal(27, parsed.Value.TemperatureC);
    }

    [Fact]
    public void ParseNvmeHealthLog_PageWithOnlyMediaErrors_IsNotTreatedAsEmpty()
    {
        var log = new byte[512];
        BinaryPrimitives.WriteUInt64LittleEndian(log.AsSpan(160, 8), 1);

        var parsed = SmartLifetimeReader.ParseNvmeHealthLog(log);

        Assert.NotNull(parsed);
        Assert.Equal(1, parsed.Value.MediaErrors);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(100, 100, 100)]
    [InlineData(101, 101, null)]
    [InlineData(255, 255, null)]
    public void ParseNvmeHealthLog_PercentBoundaries(byte value, int expectedUsed, int? expectedSpare)
    {
        // NVMe Percentage Used may exceed 100 once rated endurance is passed; spare cannot.
        var parsed = SmartLifetimeReader.ParseNvmeHealthLog(Log(used: value, spare: value))!.Value;
        Assert.Equal(expectedUsed, parsed.PercentUsed);
        Assert.Equal(expectedSpare, parsed.AvailableSparePercent);
    }

    [Fact]
    public void ParseNvmeHealthLog_SaturatesLargeCounters()
    {
        var log = Log(unitsRead: ulong.MaxValue, unitsWritten: ulong.MaxValue,
            powerHours: ulong.MaxValue, shutdowns: ulong.MaxValue, mediaErrors: ulong.MaxValue);
        var value = SmartLifetimeReader.ParseNvmeHealthLog(log)!.Value;
        Assert.Equal(long.MaxValue, value.BytesWritten);
        Assert.Equal(long.MaxValue, value.BytesRead);
        Assert.Equal(long.MaxValue, value.PowerOnHours);
        Assert.Equal(long.MaxValue, value.UnsafeShutdowns);
        Assert.Equal(long.MaxValue, value.MediaErrors);
    }

    [Fact]
    public void Read_InvalidDriveAndLiveNvme_AreSafe()
    {
        Assert.Null(SmartLifetimeReader.Read(int.MaxValue));
        _ = SmartLifetimeReader.Read(0);
    }

    // Windows SDK ntddscsi.h ATA_PASS_THROUGH_EX: size, TimeOutValue, DataBufferOffset, CurrentTaskFile.
    [Theory]
    [InlineData(8, 48, 12, 24, 40)]
    [InlineData(4, 40, 12, 20, 32)]
    public void AtaPassThroughLayout_MatchesTheWindowsSdk(
        int pointerSize, int size, int timeOutValue, int dataBufferOffset, int currentTaskFile)
    {
        var layout = new SmartLifetimeReader.AtaPassThroughLayout(pointerSize);

        Assert.Equal(size, layout.Size);
        Assert.Equal(timeOutValue, layout.TimeOutValueOffset);
        Assert.Equal(dataBufferOffset, layout.DataBufferOffsetOffset);
        Assert.Equal(currentTaskFile - 8, layout.PreviousTaskFileOffset);
        Assert.Equal(currentTaskFile, layout.CurrentTaskFileOffset);
    }

    [Fact]
    public void AtaPassThroughLayout_ForThisProcess_MatchesTheMarshalledSdkStructure()
    {
        var layout = SmartLifetimeReader.AtaPassThroughLayout.Current;

        Assert.Equal(IntPtr.Size, layout.PointerSize);
        Assert.Equal(Marshal.SizeOf<SdkAtaPassThroughEx>(), layout.Size);
        Assert.Equal(Offset(nameof(SdkAtaPassThroughEx.Length)), layout.LengthOffset);
        Assert.Equal(Offset(nameof(SdkAtaPassThroughEx.AtaFlags)), layout.AtaFlagsOffset);
        Assert.Equal(Offset(nameof(SdkAtaPassThroughEx.DataTransferLength)), layout.DataTransferLengthOffset);
        Assert.Equal(Offset(nameof(SdkAtaPassThroughEx.TimeOutValue)), layout.TimeOutValueOffset);
        Assert.Equal(Offset(nameof(SdkAtaPassThroughEx.DataBufferOffset)), layout.DataBufferOffsetOffset);
        Assert.Equal(Offset(nameof(SdkAtaPassThroughEx.PreviousTaskFile)), layout.PreviousTaskFileOffset);
        Assert.Equal(Offset(nameof(SdkAtaPassThroughEx.CurrentTaskFile)), layout.CurrentTaskFileOffset);

        static int Offset(string field) => (int)Marshal.OffsetOf<SdkAtaPassThroughEx>(field);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(4)]
    public void BuildSmartReadDataRequest_FillsTheSdkFieldsAndSmartReadDataRegisters(int pointerSize)
    {
        var layout = new SmartLifetimeReader.AtaPassThroughLayout(pointerSize);

        byte[] request = SmartLifetimeReader.BuildSmartReadDataRequest(layout);

        Assert.Equal(layout.Size + 512, request.Length);
        Assert.Equal(layout.Size, BinaryPrimitives.ReadUInt16LittleEndian(request.AsSpan(0, 2)));
        Assert.Equal(0x02, BinaryPrimitives.ReadUInt16LittleEndian(request.AsSpan(2, 2)));            // ATA_FLAGS_DATA_IN
        Assert.Equal(new byte[4], request[4..8]);                                                      // PathId, TargetId, Lun, reserved
        Assert.Equal(512u, BinaryPrimitives.ReadUInt32LittleEndian(request.AsSpan(8, 4)));             // DataTransferLength
        Assert.Equal(10u, BinaryPrimitives.ReadUInt32LittleEndian(request.AsSpan(12, 4)));             // TimeOutValue is a 32-bit ULONG
        Assert.Equal(new byte[layout.DataBufferOffsetOffset - 16], request[16..layout.DataBufferOffsetOffset]); // ReservedAsUlong (+ x64 padding)
        ulong dataBufferOffset = pointerSize == 8
            ? BinaryPrimitives.ReadUInt64LittleEndian(request.AsSpan(layout.DataBufferOffsetOffset, 8))
            : BinaryPrimitives.ReadUInt32LittleEndian(request.AsSpan(layout.DataBufferOffsetOffset, 4));
        Assert.Equal((ulong)layout.Size, dataBufferOffset);
        Assert.Equal(new byte[8], request[layout.PreviousTaskFileOffset..layout.CurrentTaskFileOffset]);
        // Features D0h (SMART READ DATA), count 1, LBA mid/high 4Fh/C2h (SMART signature), command B0h.
        Assert.Equal(
            new byte[] { 0xD0, 0x01, 0x00, 0x4F, 0xC2, 0x00, 0xB0, 0x00 },
            request[layout.CurrentTaskFileOffset..layout.Size]);
        Assert.All(request[layout.Size..], b => Assert.Equal(0, b));
    }

    [Theory]
    [InlineData(8)]
    [InlineData(4)]
    public void ParseSmartReadDataResponse_ReadsTheDataAtTheRequestedOffset(int pointerSize)
    {
        var layout = new SmartLifetimeReader.AtaPassThroughLayout(pointerSize);
        byte[] response = SmartLifetimeReader.BuildSmartReadDataRequest(layout);
        response[layout.CurrentTaskFileOffset + 6] = 0x50; // status: ready, no error
        WriteAttribute(response.AsSpan(layout.Size), slot: 3, id: 241, raw: 1_000);
        WriteAttribute(response.AsSpan(layout.Size), slot: 4, id: 242, raw: 2_000);

        var value = SmartLifetimeReader.ParseSmartReadDataResponse(response, layout);

        Assert.NotNull(value);
        Assert.Equal(512_000, value.Value.BytesWritten);
        Assert.Equal(1_024_000, value.Value.BytesRead);
        Assert.Null(value.Value.PercentUsed);
        Assert.True(value.Value.FromAtaAttributes);
    }

    [Fact]
    public void ParseSmartReadDataResponse_DriveErrorOrShortBuffer_ReturnsNull()
    {
        var layout = new SmartLifetimeReader.AtaPassThroughLayout(8);
        byte[] response = SmartLifetimeReader.BuildSmartReadDataRequest(layout);
        WriteAttribute(response.AsSpan(layout.Size), slot: 0, id: 241, raw: 1);
        response[layout.CurrentTaskFileOffset + 6] = 0x51; // status ERR bit set: the drive aborted the command

        Assert.Null(SmartLifetimeReader.ParseSmartReadDataResponse(response, layout));
        Assert.Null(SmartLifetimeReader.ParseSmartReadDataResponse(response.AsSpan(0, response.Length - 1), layout));
    }

    [Fact]
    public void ParseAtaSmartData_ReadsTheFortyEightBitRawValueAndIgnoresOtherAttributes()
    {
        var data = new byte[512];
        WriteAttribute(data, slot: 0, id: 9, raw: 12_345);                  // power-on hours, not lifetime I/O
        WriteAttribute(data, slot: 29, id: 241, raw: 0xFFFF_FFFF_FFFF);     // last slot, widest raw value
        data[2 + 29 * 12 + 11] = 0xFF;                                      // reserved byte after the raw value is ignored

        var value = SmartLifetimeReader.ParseAtaSmartData(data);

        Assert.NotNull(value);
        Assert.Equal(0xFFFF_FFFF_FFFFL * 512, value.Value.BytesWritten);
        Assert.Equal(0, value.Value.BytesRead);
        Assert.Null(SmartLifetimeReader.ParseAtaSmartData(new byte[512]));
        Assert.Null(SmartLifetimeReader.ParseAtaSmartData(new byte[511]));
    }

    private static void WriteAttribute(Span<byte> data, int slot, byte id, long raw)
    {
        int e = 2 + slot * 12;
        data[e] = id;
        for (int i = 0; i < 6; i++)
            data[e + 5 + i] = (byte)(raw >> (8 * i));
    }

    /// <summary>The SDK definition, marshalled by the runtime for this process's architecture.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct SdkAtaPassThroughEx
    {
        public ushort Length;
        public ushort AtaFlags;
        public byte PathId;
        public byte TargetId;
        public byte Lun;
        public byte ReservedAsUchar;
        public uint DataTransferLength;
        public uint TimeOutValue;
        public uint ReservedAsUlong;
        public nuint DataBufferOffset;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public byte[] PreviousTaskFile;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public byte[] CurrentTaskFile;
    }

    private static byte[] Log(
        ulong unitsRead = 1,
        ulong unitsWritten = 1,
        int kelvin = 300,
        byte used = 1,
        byte spare = 99,
        byte warning = 0,
        ulong powerHours = 1,
        ulong shutdowns = 1,
        ulong mediaErrors = 0)
    {
        var log = new byte[512];
        log[0] = warning;
        BinaryPrimitives.WriteUInt16LittleEndian(log.AsSpan(1, 2), (ushort)kelvin);
        log[3] = spare;
        log[5] = used;
        BinaryPrimitives.WriteUInt64LittleEndian(log.AsSpan(32, 8), unitsRead);
        BinaryPrimitives.WriteUInt64LittleEndian(log.AsSpan(48, 8), unitsWritten);
        BinaryPrimitives.WriteUInt64LittleEndian(log.AsSpan(128, 8), powerHours);
        BinaryPrimitives.WriteUInt64LittleEndian(log.AsSpan(144, 8), shutdowns);
        BinaryPrimitives.WriteUInt64LittleEndian(log.AsSpan(160, 8), mediaErrors);
        return log;
    }
}
