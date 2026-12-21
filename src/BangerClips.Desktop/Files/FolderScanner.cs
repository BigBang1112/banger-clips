namespace BangerClips.Desktop.Files;

/// <summary>Finds the videos in a folder the user chose, granting each one so the editor can name it by ID.</summary>
internal static class FolderScanner
{
    private static readonly string[] VideoExtensions = [".mp4", ".m4v", ".mov", ".mkv", ".webm"];

    // Links are not followed, so a junction can neither pull in files from outside the folder nor loop forever.
    private static readonly EnumerationOptions Options = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System,
        MatchType = MatchType.Simple,
    };

    public static ScannedFolder Scan(string rootPath, FileGrants grants)
    {
        ArgumentException.ThrowIfNullOrEmpty(rootPath);
        ArgumentNullException.ThrowIfNull(grants);
        var root = new DirectoryInfo(Path.GetFullPath(rootPath));
        if (!root.Exists)
        {
            throw new DirectoryNotFoundException("The chosen folder no longer exists.");
        }

        var files = new List<ScannedFile>();
        var problems = new List<string>();
        foreach (var info in root.EnumerateFiles("*", Options))
        {
            if (!VideoExtensions.Contains(info.Extension, StringComparer.OrdinalIgnoreCase) || info.Name.StartsWith('.'))
            {
                continue;
            }

            var relativePath = RelativePath(root, info);
            try
            {
                var file = grants.Grant(info.FullName);
                files.Add(new ScannedFile(file.Id, relativePath, file.Size, LastModified(info)));
            }
            catch (IOException)
            {
                problems.Add($"{relativePath} could not be read.");
            }
        }

        files.Sort((first, second) => StringComparer.OrdinalIgnoreCase.Compare(first.RelativePath, second.RelativePath));
        return new ScannedFolder(RootName(root), files, problems);
    }

    public static long LastModified(FileInfo info) => new DateTimeOffset(info.LastWriteTimeUtc).ToUnixTimeMilliseconds();

    // A drive root has no name of its own, so its letter names it instead.
    private static string RootName(DirectoryInfo root) =>
        root.Name.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar, Path.VolumeSeparatorChar) is { Length: > 0 } name
            ? name
            : "Folder";

    private static string RelativePath(DirectoryInfo root, FileInfo file) =>
        $"{RootName(root)}/{Path.GetRelativePath(root.FullName, file.FullName).Replace(Path.DirectorySeparatorChar, '/')}";
}
