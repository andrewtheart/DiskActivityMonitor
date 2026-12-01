using System.Diagnostics;

namespace DiskActivityMonitor.Core.Collection;

/// <summary>
/// Samples the Windows "PhysicalDisk\Disk Read/Write Bytes/sec" performance counters and
/// converts the per-second rates into byte totals over the elapsed sampling interval.
///
/// These per-disk counters are the authoritative source for SSD-wear monitoring because
/// they reflect bytes that actually reached the device.
/// </summary>
public sealed class DiskPerformanceSampler : IDisposable
{
    private sealed record DiskCounters(string DiskNumber, PerformanceCounter Read, PerformanceCounter Write);

    private List<DiskCounters> _counters = new();
    private readonly Dictionary<string, string> _counterErrors = new(StringComparer.Ordinal);

    public IReadOnlyList<string> InstanceNames { get; private set; } = Array.Empty<string>();

    public DiskPerformanceSampler()
    {
        Initialize();
    }

    /// <summary>
    /// The latest error binding or reading the counters for a Windows disk number since the last
    /// <see cref="Initialize"/>, or null when there was none.
    /// </summary>
    public string? GetCounterError(string diskNumber) => _counterErrors.GetValueOrDefault(diskNumber);

    /// <summary>(Re)builds the counter set from the current PhysicalDisk instances.</summary>
    public void Initialize()
    {
        DisposeCounters();
        _counterErrors.Clear();
        var fresh = new List<DiskCounters>();
        var category = new PerformanceCounterCategory("PhysicalDisk");
        var instances = category.GetInstanceNames();
        InstanceNames = instances;

        foreach (var instance in instances)
        {
            if (!DiskDetector.TryParseInstance(instance, out var diskNumber, out _))
                continue;
            try
            {
                var read = new PerformanceCounter("PhysicalDisk", "Disk Read Bytes/sec", instance, readOnly: true);
                var write = new PerformanceCounter("PhysicalDisk", "Disk Write Bytes/sec", instance, readOnly: true);
                // Prime: the first NextValue() of a rate counter always returns 0.
                read.NextValue();
                write.NextValue();
                fresh.Add(new DiskCounters(diskNumber, read, write));
            }
            catch (Exception ex)
            {
                // A disk can disappear (removable media) between enumeration and binding.
                _counterErrors[diskNumber] = $"binding its counters failed: {ex.GetType().Name}: {ex.Message}";
            }
        }

        _counters = fresh;
    }

    /// <summary>
    /// True when the PhysicalDisk instances (disk numbers and their volume letters) differ from
    /// the ones <see cref="Initialize"/> bound, i.e. a disk arrived, left or was renumbered.
    /// False when the category cannot be read.
    /// </summary>
    public bool InstancesChanged()
    {
        try
        {
            var current = new PerformanceCounterCategory("PhysicalDisk").GetInstanceNames();
            return !current.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(InstanceNames);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Returns bytes read/written per Windows disk number since the previous sample, computed as
    /// (current rate in bytes/sec) * elapsedSeconds. A disk number whose counter could not be read
    /// (typically because the disk was removed) is left out and added to <paramref name="failedDiskNumbers"/>.
    /// </summary>
    public Dictionary<string, (long Read, long Write)> SampleBytes(double elapsedSeconds, ICollection<string>? failedDiskNumbers = null)
    {
        var result = new Dictionary<string, (long Read, long Write)>();
        if (elapsedSeconds <= 0) return result;

        foreach (var c in _counters)
        {
            try
            {
                long read = (long)(c.Read.NextValue() * elapsedSeconds);
                long write = (long)(c.Write.NextValue() * elapsedSeconds);
                if (read < 0) read = 0;
                if (write < 0) write = 0;

                if (result.TryGetValue(c.DiskNumber, out var cur))
                    result[c.DiskNumber] = (cur.Read + read, cur.Write + write);
                else
                    result[c.DiskNumber] = (read, write);
            }
            catch (Exception ex)
            {
                // Skip an unavailable counter; it recovers on the next Initialize().
                _counterErrors[c.DiskNumber] = $"reading its counters failed: {ex.GetType().Name}: {ex.Message}";
                if (failedDiskNumbers is not null && !failedDiskNumbers.Contains(c.DiskNumber))
                    failedDiskNumbers.Add(c.DiskNumber);
            }
        }

        return result;
    }

    private void DisposeCounters()
    {
        foreach (var c in _counters)
        {
            c.Read.Dispose();
            c.Write.Dispose();
        }
        _counters.Clear();
    }

    public void Dispose() => DisposeCounters();
}
