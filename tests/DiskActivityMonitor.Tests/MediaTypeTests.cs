using DiskActivityMonitor.Core.Collection;
using DiskActivityMonitor.Core.Models;

namespace DiskActivityMonitor.Tests;

/// <summary>
/// Issue #6: an old hard disk that Windows leaves "unspecified" was labelled SSD, which also put it
/// in the tray tooltip instead of the SSD that holds Windows.
/// </summary>
public class MediaTypeTests
{
    private const ushort Unspecified = 0;
    private const ushort Sata = 11;
    private const ushort Nvme = 17;
    private const ushort Raid = 8;

    [Fact]
    public void ClassifyMedia_UnspecifiedWithZeroOrNoSpindleSpeed_IsNotAssumedToBeAnSsd()
    {
        // The reporter's ST3500630AS: no rotation rate reported, and no seek-penalty answer either.
        Assert.Equal(DiskMediaType.Unknown, DiskDetector.ClassifyMedia(Unspecified, 0, Sata, () => null));
        Assert.Equal(DiskMediaType.Unknown, DiskDetector.ClassifyMedia(Unspecified, null, Sata, () => null));
        Assert.Equal(DiskMediaType.Unknown, DiskDetector.ClassifyMedia(Unspecified, 0, Raid, () => null));
    }

    [Theory]
    [InlineData(true, DiskMediaType.Hdd)]
    [InlineData(false, DiskMediaType.Ssd)]
    public void ClassifyMedia_Unspecified_UsesTheDevicesOwnSeekPenalty(bool incursSeekPenalty, DiskMediaType expected)
    {
        Assert.Equal(expected, DiskDetector.ClassifyMedia(Unspecified, 0, Sata, () => incursSeekPenalty));
        // The device's answer outranks the bus and the "rotating, speed unknown" value.
        Assert.Equal(expected, DiskDetector.ClassifyMedia(Unspecified, null, Nvme, () => incursSeekPenalty));
        Assert.Equal(expected, DiskDetector.ClassifyMedia(Unspecified, uint.MaxValue, Sata, () => incursSeekPenalty));
    }

    [Fact]
    public void ClassifyMedia_Unspecified_AStatedRotationRateIsAHardDiskEvenOnNvme()
    {
        Func<bool?> unexpected = () => throw new InvalidOperationException("the device should not be queried");

        Assert.Equal(DiskMediaType.Hdd, DiskDetector.ClassifyMedia(Unspecified, 7200, Sata, unexpected));
        Assert.Equal(DiskMediaType.Hdd, DiskDetector.ClassifyMedia(Unspecified, 7200, Nvme, unexpected));
    }

    [Fact]
    public void ClassifyMedia_Unspecified_WithoutAnAnswerRotatingAtUnknownSpeedIsAHardDiskAndNvmeAnSsd()
    {
        Assert.Equal(DiskMediaType.Hdd, DiskDetector.ClassifyMedia(Unspecified, uint.MaxValue, Raid, () => null));
        Assert.Equal(DiskMediaType.Hdd, DiskDetector.ClassifyMedia(Unspecified, uint.MaxValue, Nvme, () => null));
        Assert.Equal(DiskMediaType.Ssd, DiskDetector.ClassifyMedia(Unspecified, 0, Nvme, () => null));
    }

    [Theory]
    [InlineData(3, DiskMediaType.Hdd)]
    [InlineData(4, DiskMediaType.Ssd)]
    [InlineData(5, DiskMediaType.Scm)]
    public void ClassifyMedia_ReportedMediaTypeIsTrusted(ushort reported, DiskMediaType expected)
        => Assert.Equal(expected, DiskDetector.ClassifyMedia(reported, 0, Sata, () => !(expected == DiskMediaType.Hdd)));

    [Theory]
    [InlineData(new byte[] { 12, 0, 0, 0, 12, 0, 0, 0, 1, 0, 0, 0 }, 12u, true)]
    [InlineData(new byte[] { 12, 0, 0, 0, 12, 0, 0, 0, 0, 0, 0, 0 }, 12u, false)]
    [InlineData(new byte[] { 12, 0, 0, 0, 12, 0, 0, 0, 1, 0, 0, 0 }, 8u, null)]   // reply too short for the flag
    [InlineData(new byte[] { 12, 0, 0, 0, 8, 0, 0, 0, 1, 0, 0, 0 }, 12u, null)]   // descriptor claims no flag
    public void ParseSeekPenaltyDescriptor_ReadsTheFlagOnlyFromACompleteReply(byte[] descriptor, uint returned, bool? expected)
        => Assert.Equal(expected, StorageProperties.ParseSeekPenaltyDescriptor(descriptor, returned));

    [Fact]
    public void QueryIncursSeekPenalty_SendsTheSeekPenaltyPropertyQueryToTheDrive()
    {
        string? path = null;
        uint code = 0;
        byte[]? sent = null;
        bool? answer = StorageProperties.QueryIncursSeekPenalty(3, (string devicePath, uint ioControlCode, byte[] input, byte[] output, out uint returned) =>
        {
            (path, code, sent) = (devicePath, ioControlCode, input.ToArray());
            byte[] descriptor = [12, 0, 0, 0, 12, 0, 0, 0, 1];
            descriptor.CopyTo(output, 0);
            returned = (uint)descriptor.Length;
            return true;
        });

        Assert.True(answer);
        Assert.Equal(@"\\.\PhysicalDrive3", path);
        Assert.Equal(0x002D1400u, code);   // IOCTL_STORAGE_QUERY_PROPERTY
        // StorageDeviceSeekPenaltyProperty (7), PropertyStandardQuery (0), AdditionalParameters.
        Assert.Equal(new byte[] { 7, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, sent);

        Assert.Null(StorageProperties.QueryIncursSeekPenalty(3, (string _, uint _, byte[] _, byte[] _, out uint returned) => { returned = 0; return false; }));
        Assert.Null(StorageProperties.QueryIncursSeekPenalty(3, (string _, uint _, byte[] _, byte[] _, out uint returned) => throw new IOException("gone")));
    }

    [Fact]
    public void QueryIncursSeekPenalty_ADiskThatDoesNotExistGivesNoAnswer()
    {
        Assert.Null(StorageProperties.QueryIncursSeekPenalty(-1));
        Assert.Null(StorageProperties.QueryIncursSeekPenalty(9_999));
        // Disk 0 exists on every machine; whatever it answers must not throw.
        _ = StorageProperties.QueryIncursSeekPenalty(0);
    }
}
