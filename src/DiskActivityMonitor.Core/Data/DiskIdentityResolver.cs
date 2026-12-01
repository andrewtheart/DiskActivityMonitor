using System.Globalization;
using DiskActivityMonitor.Core.Models;

namespace DiskActivityMonitor.Core.Data;

/// <summary>A drive the database already holds, as identity resolution sees it.</summary>
internal sealed record KnownDisk(
    string DiskId,
    string? UniqueId,
    int? DeviceNumber,
    string Serial,
    long SizeBytes,
    long LastSeenUnix,
    string FriendlyName = "",
    string InstanceName = "");

/// <summary>
/// Where a detected drive's data is recorded. <paramref name="IdentityConfirmed"/> means the drive
/// reported a unique id that belongs to it alone, so the row can store it. <paramref name="SamplesTrusted"/>
/// is false when the scan read nothing about the drive and its counter instance (disk number and
/// volume letters) changed since the row was last seen, so its writes may belong to another drive.
/// </summary>
internal readonly record struct DiskAssignment(
    DiskInfo Detected,
    string DiskId,
    bool IsNew,
    bool IdentityConfirmed,
    bool SamplesTrusted = true);

/// <summary>
/// Maps the drives one scan found onto persistent drive ids, so history, lifetime counters and
/// per-drive settings follow the physical drive rather than its Windows disk number. Windows can
/// give a drive another number after a reconnect or restart, and give its old number to a
/// different drive.
///
/// In order: a drive keeps the row that holds its own unique id, unless the row's serial or size
/// contradicts it (then the id belongs to a bridge or enclosure, not the drive). Next, a row
/// matching its serial number and size, at the drive's current number first, and at another number
/// only when no other drive in the scan reports that serial. Next, the row last seen at its disk
/// number, when nothing about that row contradicts the drive; when the scan read nothing about the
/// drive (the Windows storage query failed) it keeps that row, because a failed query is not
/// evidence of a replacement. Anything else gets a new id. Two drives in one scan never share a row.
/// </summary>
internal static class DiskIdentityResolver
{
    public static IReadOnlyList<DiskAssignment> Resolve(IReadOnlyList<KnownDisk> known, IReadOnlyList<DiskInfo> detected)
    {
        ArgumentNullException.ThrowIfNull(known);
        ArgumentNullException.ThrowIfNull(detected);

        // A unique id or serial identifies a drive only if no other drive in this scan reports it too.
        var uniqueIdCounts = CountBy(detected.Where(disk => disk.HasStorageMetadata).Select(disk => disk.UniqueId));
        var serialCounts = CountBy(detected.Where(disk => disk.HasStorageMetadata && IsUsableSerial(disk.SerialNumber))
            .Select(disk => disk.SerialNumber));
        bool HasOwnId(DiskInfo disk) => disk.HasStorageMetadata
            && !string.IsNullOrWhiteSpace(disk.UniqueId)
            && uniqueIdCounts[disk.UniqueId.Trim()] == 1;
        bool HasOwnSerial(DiskInfo disk) => disk.HasStorageMetadata
            && IsUsableSerial(disk.SerialNumber)
            && serialCounts[disk.SerialNumber.Trim()] == 1;

        var assigned = new DiskAssignment?[detected.Count];
        var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Assign(int index, KnownDisk row, bool samplesTrusted = true)
        {
            claimed.Add(row.DiskId);
            assigned[index] = new DiskAssignment(detected[index], row.DiskId, IsNew: false, HasOwnId(detected[index]), samplesTrusted);
        }

        // Rows this drive's serial number matches. A drive with its own unique id never takes a row
        // that recorded a different one.
        IEnumerable<KnownDisk> SerialRows(DiskInfo disk) => known.Where(row => !claimed.Contains(row.DiskId)
            && SameSerial(row.Serial, disk.SerialNumber)
            && !SizeConflicts(row.SizeBytes, disk.SizeBytes)
            && (string.IsNullOrWhiteSpace(row.UniqueId) || !HasOwnId(disk)));

        // 1. The row that already holds this drive's unique id.
        for (int i = 0; i < detected.Count; i++)
        {
            if (!HasOwnId(detected[i]))
                continue;
            var row = known.FirstOrDefault(row => !claimed.Contains(row.DiskId)
                && SameText(row.UniqueId, detected[i].UniqueId)
                && !IdentityConflicts(row, detected[i]));
            if (row is not null)
                Assign(i, row);
        }

        // 2a. A row with this drive's serial number, at the drive's current number.
        for (int i = 0; i < detected.Count; i++)
        {
            var disk = detected[i];
            if (assigned[i] is not null || !disk.HasStorageMetadata || !IsUsableSerial(disk.SerialNumber))
                continue;
            var row = SerialRows(disk).FirstOrDefault(row => row.DeviceNumber == disk.DeviceNumber);
            if (row is not null)
                Assign(i, row);
        }

        // 2b. A row with this drive's serial number at another number, when the serial is this drive's
        //     alone in the scan. Rows recorded before unique ids were stored can share a serial when
        //     the drive moved between numbers; the most recently seen one keeps its history.
        for (int i = 0; i < detected.Count; i++)
        {
            var disk = detected[i];
            if (assigned[i] is not null || !HasOwnSerial(disk))
                continue;
            var row = SerialRows(disk).OrderByDescending(row => row.LastSeenUnix).FirstOrDefault();
            if (row is not null)
                Assign(i, row);
        }

        // 3. The row last seen at this disk number, if nothing shows it belongs to another drive.
        for (int i = 0; i < detected.Count; i++)
        {
            var disk = detected[i];
            if (assigned[i] is not null || disk.DeviceNumber is null)
                continue;
            var row = known.FirstOrDefault(row => !claimed.Contains(row.DiskId) && row.DeviceNumber == disk.DeviceNumber);
            if (row is null)
                continue;

            if (!disk.HasStorageMetadata)
            {
                // No identity was read, so a replacement is unproven. Its writes are still credited to
                // the row only while its counter instance is unchanged.
                Assign(i, row, SameText(row.InstanceName, disk.InstanceName));
            }
            else if (!UniqueIdsContradict(row, disk) && !MetadataConflicts(row, disk))
            {
                Assign(i, row);
            }
        }

        // 4. A new id: the drive's disk number when no row uses it, else the next unused number.
        var usedIds = new HashSet<string>(known.Select(row => row.DiskId), StringComparer.OrdinalIgnoreCase);
        long nextId = known.Select(row => long.TryParse(row.DiskId, NumberStyles.None, CultureInfo.InvariantCulture, out long id) ? id : -1)
            .DefaultIfEmpty(-1)
            .Max() + 1;
        for (int i = 0; i < detected.Count; i++)
        {
            if (assigned[i] is not null)
                continue;
            var disk = detected[i];
            string? preferred = disk.DeviceNumber?.ToString(CultureInfo.InvariantCulture);
            string id;
            if (preferred is not null && !usedIds.Contains(preferred))
            {
                id = preferred;
            }
            else
            {
                while (usedIds.Contains(nextId.ToString(CultureInfo.InvariantCulture)))
                    nextId++;
                id = nextId.ToString(CultureInfo.InvariantCulture);
            }
            usedIds.Add(id);
            assigned[i] = new DiskAssignment(disk, id, IsNew: true, HasOwnId(disk));
        }

        return assigned.Select(assignment => assignment!.Value).ToList();
    }

    /// <summary>Unique ids reported by more than one detected drive, which identify none of them.</summary>
    internal static IReadOnlyList<string> SharedUniqueIds(IReadOnlyList<DiskInfo> detected)
        => CountBy(detected.Where(disk => disk.HasStorageMetadata).Select(disk => disk.UniqueId))
            .Where(pair => pair.Value > 1)
            .Select(pair => pair.Key)
            .ToList();

    /// <summary>
    /// True for a serial number that can tell drives apart. Bridges and virtual disks often report
    /// nothing, or a placeholder such as "0000000000000000".
    /// </summary>
    internal static bool IsUsableSerial(string? serial)
    {
        var significant = (serial ?? "").Where(ch => !char.IsWhiteSpace(ch) && ch is not ('_' or '-' or '.')).ToList();
        return significant.Count >= 4 && significant.Distinct().Skip(1).Any();
    }

    private static Dictionary<string, int> CountBy(IEnumerable<string> values)
        => values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .GroupBy(value => value.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);

    private static bool SameText(string? left, string? right)
        => !string.IsNullOrWhiteSpace(left) && !string.IsNullOrWhiteSpace(right)
            && string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);

    private static bool SameSerial(string? stored, string? detected)
        => IsUsableSerial(stored) && IsUsableSerial(detected) && SameText(stored, detected);

    private static bool SizeConflicts(long stored, long detected) => stored > 0 && detected > 0 && stored != detected;

    /// <summary>A different serial or capacity: the row is another drive even if a unique id matches.</summary>
    private static bool IdentityConflicts(KnownDisk row, DiskInfo disk)
        => (IsUsableSerial(row.Serial) && IsUsableSerial(disk.SerialNumber) && !SameSerial(row.Serial, disk.SerialNumber))
            || SizeConflicts(row.SizeBytes, disk.SizeBytes);

    /// <summary>
    /// <see cref="IdentityConflicts"/>, or a different model when the serial numbers cannot decide.
    /// Used where nothing positively identifies the drive.
    /// </summary>
    private static bool MetadataConflicts(KnownDisk row, DiskInfo disk)
        => IdentityConflicts(row, disk)
            || (!(IsUsableSerial(row.Serial) && IsUsableSerial(disk.SerialNumber))
                && !string.IsNullOrWhiteSpace(row.FriendlyName) && !string.IsNullOrWhiteSpace(disk.FriendlyName)
                && !SameText(row.FriendlyName, disk.FriendlyName));

    private static bool UniqueIdsContradict(KnownDisk row, DiskInfo disk)
        => !string.IsNullOrWhiteSpace(row.UniqueId) && !string.IsNullOrWhiteSpace(disk.UniqueId)
            && !SameText(row.UniqueId, disk.UniqueId);
}
