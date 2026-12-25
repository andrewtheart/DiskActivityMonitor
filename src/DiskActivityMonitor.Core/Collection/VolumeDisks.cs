namespace DiskActivityMonitor.Core.Collection;

/// <summary>
/// Which physical disks hold each drive letter, asked of the volume driver, which reads nothing from the
/// disks to answer. The names of the PhysicalDisk counters carry letters too, but a process goes on
/// seeing the ones it saw first until a disk arrives or leaves, however late a letter is assigned.
/// </summary>
public static class VolumeDisks
{
    private const uint IOCTL_VOLUME_GET_VOLUME_DISK_EXTENTS = 0x00560000;
    private const int MaxExtents = 32;

    /// <summary>
    /// The Windows disk numbers behind each drive letter ("C:"), more than one for a spanned volume. Only
    /// letters of fixed and removable drives are asked about, so no network or optical drive is touched.
    /// </summary>
    public static IReadOnlyDictionary<string, int[]> Read()
    {
        var disks = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase);
        // The volume map leaves out letters made with subst, which are no drives of their own.
        foreach (string letter in FileTargetNormalizer.BuildVolumeMap().Values)
        {
            if (new DriveInfo(letter).DriveType is DriveType.Fixed or DriveType.Removable
                && Query(letter) is { Length: > 0 } numbers)
                disks[letter] = numbers;
        }
        return disks;
    }

    /// <summary>
    /// The letters on one disk, as "C: D:". When the volume driver names none, the counter's own
    /// <paramref name="counterLetters"/> are kept, except those it places on another disk.
    /// </summary>
    internal static string LettersOn(int diskNumber, IReadOnlyDictionary<string, int[]> volumeDisks, string counterLetters)
    {
        List<string> letters = volumeDisks.Where(volume => volume.Value.Contains(diskNumber)).Select(volume => volume.Key).ToList();
        if (letters.Count == 0)
            letters.AddRange(counterLetters.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(letter => !volumeDisks.ContainsKey(letter)));
        return string.Join(' ', letters.Order(StringComparer.OrdinalIgnoreCase));
    }

    private static int[] Query(string letter)
    {
        // VOLUME_DISK_EXTENTS: a count, then for each extent 24 bytes that start with the disk number.
        var output = new byte[8 + 24 * MaxExtents];
        return StorageProperties.SendIoctl($@"\\.\{letter}", IOCTL_VOLUME_GET_VOLUME_DISK_EXTENTS, [], output, out uint returned) && returned >= 8
            ? Enumerable.Range(0, Math.Min(BitConverter.ToInt32(output, 0), MaxExtents))
                .Select(extent => BitConverter.ToInt32(output, 8 + 24 * extent))
                .Distinct()
                .ToArray()
            : [];
    }
}
