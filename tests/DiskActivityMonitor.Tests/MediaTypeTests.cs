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
        Assert.Equal(DiskMediaType.Unknown, DiskDetector.ClassifyMedia(Unspecified, uint.MaxValue, Raid, () => null));
    }

    [Theory]
    [InlineData(true, DiskMediaType.Hdd)]
    [InlineData(false, DiskMediaType.Ssd)]
    public void ClassifyMedia_Unspecified_UsesTheDevicesOwnSeekPenalty(bool incursSeekPenalty, DiskMediaType expected)
        => Assert.Equal(expected, DiskDetector.ClassifyMedia(Unspecified, 0, Sata, () => incursSeekPenalty));

    [Fact]
    public void ClassifyMedia_Unspecified_ARotationRateOrTheNvmeBusDecidesWithoutAsking()
    {
        Func<bool?> unexpected = () => throw new InvalidOperationException("the device should not be queried");

        Assert.Equal(DiskMediaType.Hdd, DiskDetector.ClassifyMedia(Unspecified, 7200, Sata, unexpected));
        Assert.Equal(DiskMediaType.Ssd, DiskDetector.ClassifyMedia(Unspecified, null, Nvme, unexpected));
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
    public void QueryIncursSeekPenalty_ADiskThatDoesNotExistGivesNoAnswer()
    {
        Assert.Null(StorageProperties.QueryIncursSeekPenalty(-1));
        Assert.Null(StorageProperties.QueryIncursSeekPenalty(9_999));
        // Disk 0 exists on every machine; whatever it answers must not throw.
        _ = StorageProperties.QueryIncursSeekPenalty(0);
    }
}
