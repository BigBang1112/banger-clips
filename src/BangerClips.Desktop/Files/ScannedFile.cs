namespace BangerClips.Desktop.Files;

/// <param name="RelativePath">The path from the chosen folder's parent, with forward slashes, so it starts with the folder's name.</param>
/// <param name="LastModified">Milliseconds since the Unix epoch, as browsers report it.</param>
internal sealed record ScannedFile(string Id, string RelativePath, long Size, long LastModified);
