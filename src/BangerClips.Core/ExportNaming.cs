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

    /// <summary>The container of a re-encoded export. H.264 has no place in WebM, so those become Matroska.</summary>
    public static string EncodedContainerExtension(string sourceName)
    {
        var extension = ContainerExtension(sourceName);
        return extension == ".webm" ? ".mkv" : extension;
    }

    public static string TrimmedFileName(string sourceName) => TrimmedFileName(sourceName, ContainerExtension(sourceName));

    /// <summary>Where a folder export goes under the destination: in the same folders as its source was.</summary>
    /// <param name="sourceRelativePath">The source's path in the scanned folder, with forward slashes.</param>
    public static string TrimmedRelativePath(string sourceRelativePath, string exportFileName)
    {
        ArgumentException.ThrowIfNullOrEmpty(sourceRelativePath);
        ArgumentException.ThrowIfNullOrEmpty(exportFileName);
        var slash = sourceRelativePath.LastIndexOf('/');
        return slash < 0 ? exportFileName : string.Concat(sourceRelativePath.AsSpan(0, slash + 1), exportFileName);
    }

    public static string TrimmedFileName(string sourceName, string extension)
    {
        ArgumentNullException.ThrowIfNull(sourceName);
        ArgumentException.ThrowIfNullOrWhiteSpace(extension);
        var baseName = Path.GetFileNameWithoutExtension(sourceName);
        return $"{(baseName.Length > 0 ? baseName : "clip")} (trimmed){extension}";
    }
}
