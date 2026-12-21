namespace BangerClips.Desktop.Files;

/// <summary>The folder exports are saved under, keeping the layout of the scanned folder.</summary>
internal sealed class DestinationFolder(string rootPath)
{
    private readonly string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootPath));

    public string Name => Path.GetFileName(root) is { Length: > 0 } name ? name : root;

    /// <summary>Copies a file to a path under the folder, creating its folders; an existing file is never replaced.</summary>
    /// <exception cref="ArgumentException">The path is not a plain relative path inside the folder.</exception>
    /// <exception cref="IOException">The file already exists.</exception>
    public async Task SaveAsync(string sourcePath, string relativePath, CancellationToken cancellationToken)
    {
        var destination = Resolve(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        FileStream target;
        try
        {
            target = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81_920, useAsync: true);
        }
        catch (IOException) when (Path.Exists(destination))
        {
            throw new IOException($"{relativePath} already exists in the destination. BangerClips never replaces files.");
        }

        try
        {
            await using (target)
            {
                await using var source = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81_920, useAsync: true);
                await source.CopyToAsync(target, cancellationToken);
            }
        }
        catch
        {
            // Only the partial file this call created is removed, never one that was there before.
            File.Delete(destination);
            throw;
        }
    }

    private string Resolve(string relativePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(relativePath);
        var segments = relativePath.Split('/');
        if (Path.IsPathRooted(relativePath) ||
            segments.Any(segment => segment.Length == 0 || segment is "." or ".." || segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
        {
            throw new ArgumentException($"{relativePath} is not a relative path.", nameof(relativePath));
        }

        var destination = Path.GetFullPath(Path.Combine([root, .. segments]));
        var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        if (!destination.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"{relativePath} is outside the destination.", nameof(relativePath));
        }

        return destination;
    }
}
