using System.Runtime.InteropServices;
using System.Text;
using DiskActivityMonitor.Core.Models;

namespace DiskActivityMonitor.Core.Collection;

/// <summary>
/// Turns raw kernel file paths into something a person can act on: a drive-letter path plus a
/// classification of the work the write represents.
///
/// This is what makes writes attributed to the kernel <c>System</c> process explainable. System
/// (PID 4) issues writes on behalf of the whole machine - the cache manager flushing pages other
/// applications dirtied, NTFS metadata and journal updates, the memory manager writing the paging
/// file, and kernel-mode drivers - so the target file, not the process name, identifies the work.
/// </summary>
public static class FileTargetNormalizer
{
    /// <summary>
    /// Stand-in path for the bytes a process wrote to files that were too small or too numerous to
    /// list individually. Without it a breakdown of a scattered writer would silently lose most of
    /// its bytes.
    /// </summary>
    public const string OtherFilesPath = "(all other files)";
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int QueryDosDeviceW(string lpDeviceName, StringBuilder lpTargetPath, int ucchMax);

    /// <summary>
    /// Maps NT device prefixes (<c>\Device\HarddiskVolume3</c>) to their drive letter (<c>C:</c>).
    /// Rebuilt by callers occasionally so newly mounted volumes are picked up. Letters made with subst are
    /// left out: they stand for a folder or another letter (<c>\??\C:\Projects</c>), not for a device.
    /// </summary>
    public static Dictionary<string, string> BuildVolumeMap() => BuildVolumeMap(QueryDosDevice);

    internal static Dictionary<string, string> BuildVolumeMap(Func<string, string?> queryDosDevice)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (char letter = 'A'; letter <= 'Z'; letter++)
        {
            string dosName = $"{letter}:";
            if (queryDosDevice(dosName) is { } device && device.StartsWith(@"\Device\", StringComparison.OrdinalIgnoreCase))
                map[device] = dosName;
        }
        return map;
    }

    private static string? QueryDosDevice(string dosName)
    {
        var target = new StringBuilder(1024);
        try
        {
            return QueryDosDeviceW(dosName, target, target.Capacity) == 0 ? null : target.ToString();
        }
        catch (DllNotFoundException)
        {
            return null;
        }
    }

    /// <summary>
    /// Rewrites a raw kernel path into a readable one: NT device prefixes become drive letters,
    /// <c>\??\</c> prefixes are stripped and the multiple-UNC-provider device becomes <c>\\</c>.
    /// Unknown device paths are returned unchanged rather than discarded.
    /// </summary>
    public static string Normalize(string? rawPath, IReadOnlyDictionary<string, string>? volumeMap = null)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
            return "";

        string path = rawPath.Trim();

        if (path.StartsWith(@"\??\", StringComparison.Ordinal))
            path = path[4..];

        if (path.StartsWith(@"\Device\Mup\", StringComparison.OrdinalIgnoreCase))
            return @"\\" + path[@"\Device\Mup\".Length..];

        if (path.StartsWith(@"\Device\LanmanRedirector\", StringComparison.OrdinalIgnoreCase))
            return @"\\" + path[@"\Device\LanmanRedirector\".Length..];

        if (volumeMap is { Count: > 0 } && path.StartsWith(@"\Device\", StringComparison.OrdinalIgnoreCase))
        {
            // The device name ends at the fourth backslash: \Device\HarddiskVolume3\Windows\...
            int split = path.IndexOf('\\', @"\Device\".Length);
            string device = split < 0 ? path : path[..split];
            if (volumeMap.TryGetValue(device, out var drive))
                return split < 0 ? drive + "\\" : drive + path[split..];
        }

        return path;
    }

    /// <summary>Classifies a normalized path by the kind of work its writes represent.</summary>
    public static FileTargetKind Classify(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return FileTargetKind.Other;

        if (path.StartsWith(@"\\", StringComparison.Ordinal))
            return FileTargetKind.Network;

        string lower = path.ToLowerInvariant();
        string file = FileNameOf(lower);

        // NTFS keeps its bookkeeping in reserved $-prefixed files at the volume root.
        if (file.StartsWith('$') || lower.Contains(@"\$extend\", StringComparison.Ordinal))
            return FileTargetKind.NtfsMetadata;

        if (file is "pagefile.sys" or "swapfile.sys")
            return FileTargetKind.PagingFile;
        if (file == "hiberfil.sys")
            return FileTargetKind.Hibernation;

        if (lower.Contains(@"\system volume information\", StringComparison.Ordinal))
            return FileTargetKind.ShadowCopy;

        if (file is "ntuser.dat" or "usrclass.dat"
            || file.StartsWith("ntuser.dat", StringComparison.Ordinal)
            || file.StartsWith("usrclass.dat", StringComparison.Ordinal)
            || lower.Contains(@"\system32\config\", StringComparison.Ordinal))
            return FileTargetKind.Registry;

        if (lower.Contains(@"\winevt\logs\", StringComparison.Ordinal) || file.EndsWith(".evtx", StringComparison.Ordinal))
            return FileTargetKind.EventLog;

        if (lower.Contains(@"\softwaredistribution\", StringComparison.Ordinal)
            || lower.Contains(@"\windows\servicing\", StringComparison.Ordinal)
            || lower.Contains(@"\windows\winsxs\", StringComparison.Ordinal))
            return FileTargetKind.WindowsUpdate;

        if (file == "windows.edb" || lower.Contains(@"\search\data\", StringComparison.Ordinal))
            return FileTargetKind.SearchIndex;

        if (lower.Contains(@"\windows defender\", StringComparison.Ordinal)
            || lower.Contains(@"\windows\defender\", StringComparison.Ordinal))
            return FileTargetKind.Defender;

        if (file.EndsWith(".vhd", StringComparison.Ordinal) || file.EndsWith(".vhdx", StringComparison.Ordinal)
            || file.EndsWith(".avhdx", StringComparison.Ordinal) || file.EndsWith(".vmdk", StringComparison.Ordinal)
            || file.EndsWith(".vdi", StringComparison.Ordinal))
            return FileTargetKind.VirtualDisk;

        if (lower.Contains(@"\temp\", StringComparison.Ordinal) || lower.Contains(@"\tmp\", StringComparison.Ordinal)
            || file.EndsWith(".tmp", StringComparison.Ordinal))
            return FileTargetKind.Temporary;

        if (file.EndsWith(".log", StringComparison.Ordinal) || file.EndsWith(".etl", StringComparison.Ordinal)
            || file.EndsWith(".dmp", StringComparison.Ordinal))
            return FileTargetKind.LogFile;

        if (file.EndsWith(".db", StringComparison.Ordinal) || file.EndsWith(".sqlite", StringComparison.Ordinal)
            || file.EndsWith(".edb", StringComparison.Ordinal) || file.EndsWith(".mdf", StringComparison.Ordinal)
            || file.EndsWith(".ldf", StringComparison.Ordinal) || file.EndsWith("-wal", StringComparison.Ordinal)
            || file.EndsWith(".jdb", StringComparison.Ordinal))
            return FileTargetKind.Database;

        return FileTargetKind.Other;
    }

    /// <summary>Short label shown next to a file target.</summary>
    public static string Label(FileTargetKind kind) => kind switch
    {
        FileTargetKind.NtfsMetadata => CoreText.T("FileTarget_LabelNtfsMetadata"),
        FileTargetKind.PagingFile => CoreText.T("FileTarget_LabelPagingFile"),
        FileTargetKind.Hibernation => CoreText.T("FileTarget_LabelHibernation"),
        FileTargetKind.Registry => CoreText.T("FileTarget_LabelRegistryHive"),
        FileTargetKind.EventLog => CoreText.T("FileTarget_LabelEventLog"),
        FileTargetKind.WindowsUpdate => CoreText.T("FileTarget_LabelWindowsUpdate"),
        FileTargetKind.SearchIndex => CoreText.T("FileTarget_LabelSearchIndex"),
        FileTargetKind.Defender => CoreText.T("FileTarget_LabelDefender"),
        FileTargetKind.VirtualDisk => CoreText.T("FileTarget_LabelVirtualDisk"),
        FileTargetKind.ShadowCopy => CoreText.T("FileTarget_LabelShadowCopy"),
        FileTargetKind.Temporary => CoreText.T("FileTarget_LabelTemporary"),
        FileTargetKind.LogFile => CoreText.T("FileTarget_LabelLogFile"),
        FileTargetKind.Database => CoreText.T("FileTarget_LabelDatabase"),
        FileTargetKind.Network => CoreText.T("FileTarget_LabelNetworkPath"),
        _ => CoreText.T("FileTarget_LabelFile"),
    };

    /// <summary>One sentence explaining what causes writes to this kind of target.</summary>
    public static string Explain(FileTargetKind kind) => kind switch
    {
        FileTargetKind.NtfsMetadata =>
            CoreText.T("FileTarget_ExplainNtfsMetadata"),
        FileTargetKind.PagingFile =>
            CoreText.T("FileTarget_ExplainPagingFile"),
        FileTargetKind.Hibernation =>
            CoreText.T("FileTarget_ExplainHibernation"),
        FileTargetKind.Registry =>
            CoreText.T("FileTarget_ExplainRegistry"),
        FileTargetKind.EventLog => CoreText.T("FileTarget_ExplainEventLog"),
        FileTargetKind.WindowsUpdate => CoreText.T("FileTarget_ExplainWindowsUpdate"),
        FileTargetKind.SearchIndex => CoreText.T("FileTarget_ExplainSearchIndex"),
        FileTargetKind.Defender => CoreText.T("FileTarget_ExplainDefender"),
        FileTargetKind.VirtualDisk =>
            CoreText.T("FileTarget_ExplainVirtualDisk"),
        FileTargetKind.ShadowCopy => CoreText.T("FileTarget_ExplainShadowCopy"),
        FileTargetKind.Temporary => CoreText.T("FileTarget_ExplainTemporary"),
        FileTargetKind.LogFile => CoreText.T("FileTarget_ExplainLogFile"),
        FileTargetKind.Database => CoreText.T("FileTarget_ExplainDatabase"),
        FileTargetKind.Network => CoreText.T("FileTarget_ExplainNetwork"),
        _ => CoreText.T("FileTarget_ExplainFile"),
    };

    /// <summary>Explanation for one listed target, including the aggregate remainder row.</summary>
    public static string ExplainTarget(string? path, FileTargetKind kind)
        => string.Equals(path, OtherFilesPath, StringComparison.Ordinal)
            ? CoreText.T("FileTarget_ExplainOtherFiles")
            : Explain(kind);

    /// <summary>
    /// Explains a process whose name alone does not identify the work, or null when the process
    /// name already says who is responsible.
    /// </summary>
    public static string? ExplainProcess(string? processName) => processName switch
    {
        "System" => CoreText.T("FileTarget_ProcessSystem"),
        "Registry" => CoreText.T("FileTarget_ProcessRegistry"),
        "MemCompression" => CoreText.T("FileTarget_ProcessMemCompression"),
        _ => null,
    };

    private static string FileNameOf(string path)
    {
        int slash = path.LastIndexOf('\\');
        string name = slash >= 0 ? path[(slash + 1)..] : path;

        // Alternate data streams (e.g. $UsnJrnl:$J) keep their base name for classification.
        int colon = name.IndexOf(':');
        return colon > 0 ? name[..colon] : name;
    }
}
