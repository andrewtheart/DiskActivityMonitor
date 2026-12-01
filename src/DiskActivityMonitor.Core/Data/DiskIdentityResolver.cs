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
    long LastSeenUnix);

/// <summary>
/// Where a detected drive's data is recorded. <paramref name="IdentityConfirmed"/> means the drive
/// reported a unique id that belongs to it alone, so the row can store it.
/// </summary>
internal readonly record struct DiskAssignment(DiskInfo Detected, string DiskId, bool IsNew, bool IdentityConfirmed);

/// <summary>
/// Maps the drives one scan found onto persistent drive ids, so history, lifetime counters and
/// per-drive settings follow the physical drive rather than its Windows disk number. Windows can
/// give a drive another number after a reconnect or restart, and give its old number to a
/// different drive.
///
/// A drive that reports its own unique id keeps the row that holds that id. A row recorded before
/// ids were stored is adopted by serial number, or else by the disk number it was last seen at when
/// nothing about it contradicts the drive. When the scan has no identity for a drive (the Windows
/// storage query failed), the drive keeps the row last seen at its number: a failed query is not
/// evidence of a replacement. Anything else gets a new id, and two drives in one scan never share
/// a row.
/// </summary>
internal static class DiskIdentityResolver
{
    public static IReadOnlyList<DiskAssignment> Resolve(IReadOnlyList<KnownDisk> known, IReadOnlyList<DiskInfo> detected)
    {
        ArgumentNullException.ThrowIfNull(known);
        ArgumentNullException.ThrowIfNull(detected);

        // A unique id identifies a drive only if no other drive in this scan reports it too.
        var uniqueIdCounts = detected
            .Where(disk => disk.HasStorageMetadata && !string.IsNullOrWhiteSpace(disk.UniqueId))
            .GroupBy(disk => disk.UniqueId.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
        bool HasOwnId(DiskInfo disk) => disk.HasStorageMetadata
            && !string.IsNullOrWhiteSpace(disk.UniqueId)
            && uniqueIdCounts[disk.UniqueId.Trim()] == 1;

        var assigned = new DiskAssignment?[detected.Count];
        var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Assign(int index, KnownDisk row)
        {
            claimed.Add(row.DiskId);
            assigned[index] = new DiskAssignment(detected[index], row.DiskId, IsNew: false, HasOwnId(detected[index]));
        }

        // 1. The row that already holds this drive's unique id.
        for (int i = 0; i < detected.Count; i++)
        {
            if (!HasOwnId(detected[i]))
                continue;
            var row = known.FirstOrDefault(row => !claimed.Contains(row.DiskId)
                && string.Equals(row.UniqueId?.Trim(), detected[i].UniqueId.Trim(), StringComparison.OrdinalIgnoreCase));
            if (row is not null)
                Assign(i, row);
        }

        // 2. A row recorded before unique ids were stored, carrying this drive's serial number. Two
        //    such rows can share a serial when the drive moved between numbers under the old scheme;
        //    the one at the drive's current number, else the most recently seen, keeps its history.
        for (int i = 0; i < detected.Count; i++)
        {
            var disk = detected[i];
            if (assigned[i] is not null || !HasOwnId(disk) || !IsUsableSerial(disk.SerialNumber))
                continue;
            var row = known
                .Where(row => !claimed.Contains(row.DiskId)
                    && string.IsNullOrWhiteSpace(row.UniqueId)
                    && SameSerial(row.Serial, disk.SerialNumber)
                    && !SizeConflicts(row.SizeBytes, disk.SizeBytes))
                .OrderByDescending(row => row.DeviceNumber == disk.DeviceNumber)
                .ThenByDescending(row => row.LastSeenUnix)
                .FirstOrDefault();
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

            bool sameDrive = !disk.HasStorageMetadata
                // No identity was read, so a replacement is unproven.
                || (HasOwnId(disk)
                    // A drive with its own id takes only a row that never recorded one.
                    ? string.IsNullOrWhiteSpace(row.UniqueId) && !MetadataConflicts(row, disk)
                    : !MetadataConflicts(row, disk));
            if (sameDrive)
                Assign(i, row);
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

    /// <summary>
    /// True for a serial number that can tell drives apart. Bridges and virtual disks often report
    /// nothing, or a placeholder such as "0000000000000000".
    /// </summary>
    internal static bool IsUsableSerial(string? serial)
    {
        var significant = (serial ?? "").Where(ch => !char.IsWhiteSpace(ch) && ch is not ('_' or '-' or '.')).ToList();
        return significant.Count >= 4 && significant.Distinct().Skip(1).Any();
    }

    private static bool SameSerial(string? stored, string? detected)
        => IsUsableSerial(stored) && IsUsableSerial(detected)
            && string.Equals(stored!.Trim(), detected!.Trim(), StringComparison.OrdinalIgnoreCase);

    private static bool SizeConflicts(long stored, long detected) => stored > 0 && detected > 0 && stored != detected;

    private static bool MetadataConflicts(KnownDisk row, DiskInfo disk)
        => (IsUsableSerial(row.Serial) && IsUsableSerial(disk.SerialNumber) && !SameSerial(row.Serial, disk.SerialNumber))
            || SizeConflicts(row.SizeBytes, disk.SizeBytes);
}
