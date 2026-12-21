namespace BangerClips.Web.Interop;

/// <param name="Kind">"folder", or "downloads" where the browser can't write to a folder.</param>
/// <param name="Name">The folder's name, when there is one.</param>
public sealed record SaveDestination(string Kind, string? Name)
{
    public bool IsFolder => Kind == "folder";
}
