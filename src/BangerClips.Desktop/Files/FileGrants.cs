using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.StaticFiles;

namespace BangerClips.Desktop.Files;

/// <summary>
/// Files the user chose in a native dialog. The editor only ever names them by these random IDs, so neither it nor
/// another local process reaching the loopback server can ask for a path it was not given.
/// </summary>
internal sealed class FileGrants
{
    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    private readonly ConcurrentDictionary<string, GrantedFile> files = new(StringComparer.Ordinal);

    public GrantedFile Grant(string path)
    {
        var info = new FileInfo(Path.GetFullPath(path));
        if (!info.Exists)
        {
            throw new FileNotFoundException("The chosen file no longer exists.", info.FullName);
        }

        var contentType = ContentTypes.TryGetContentType(info.Name, out var type) ? type : "application/octet-stream";
        var file = new GrantedFile(Guid.NewGuid().ToString("N"), info.FullName, info.Name, info.Length, contentType);
        files[file.Id] = file;
        return file;
    }

    public bool TryGet(string id, [NotNullWhen(true)] out GrantedFile? file) => files.TryGetValue(id, out file);

    public void Release(string id) => files.TryRemove(id, out _);
}
