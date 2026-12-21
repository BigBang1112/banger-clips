using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace BangerClips.Desktop.Files;

/// <summary>Finished exports, kept in a temporary folder until the user saves or discards them.</summary>
internal sealed class ExportStore : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("bangerclips-exports-");
    private readonly ConcurrentDictionary<string, string> exports = new(StringComparer.Ordinal);

    public string Adopt(string path)
    {
        var id = Guid.NewGuid().ToString("N");
        var directory = root.CreateSubdirectory(id);
        var destination = Path.Combine(directory.FullName, Path.GetFileName(path));
        File.Move(path, destination);
        exports[id] = destination;
        return id;
    }

    public bool TryGet(string id, [NotNullWhen(true)] out string? path) => exports.TryGetValue(id, out path);

    public void Release(string id)
    {
        if (exports.TryRemove(id, out var path))
        {
            TryDelete(Path.GetDirectoryName(path)!);
        }
    }

    public void Dispose() => TryDelete(root.FullName);

    private static void TryDelete(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
            // A file still open elsewhere stays behind in the temp folder, which the OS cleans up.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
