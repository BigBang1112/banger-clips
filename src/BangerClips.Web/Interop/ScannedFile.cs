namespace BangerClips.Web.Interop;

/// <param name="RelativePath">The path from the chosen folder's parent, with forward slashes, so it starts with the folder's name.</param>
/// <param name="LastModified">Milliseconds since the Unix epoch.</param>
public sealed record ScannedFile(string Id, string RelativePath, long Size, long LastModified)
{
    public string Name => RelativePath[(RelativePath.LastIndexOf('/') + 1)..];
}
