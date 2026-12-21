namespace BangerClips.Core;

public static class ExportNaming
{
    private static readonly string[] KnownContainers = [".mp4", ".m4v", ".mov", ".mkv", ".webm"];

    /// <summary>The container of the export, which keeps the source's so stream copy needs no remuxing decisions.</summary>
    public static string ContainerExtension(string sourceName)
    {
        ArgumentNullException.ThrowIfNull(sourceName);
        var extension = Path.GetExtension(sourceName).ToLowerInvariant();
        return KnownContainers.Contains(extension) ? extension : ".mp4";
    }

    public static string TrimmedFileName(string sourceName)
    {
        ArgumentNullException.ThrowIfNull(sourceName);
        var baseName = Path.GetFileNameWithoutExtension(sourceName);
        return $"{(baseName.Length > 0 ? baseName : "clip")} (trimmed){ContainerExtension(sourceName)}";
    }
}
