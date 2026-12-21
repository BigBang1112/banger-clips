namespace BangerClips.Desktop.Files;

/// <param name="Problems">Files that were found but could not be added, worded for the user.</param>
internal sealed record ScannedFolder(string Root, IReadOnlyList<ScannedFile> Files, IReadOnlyList<string> Problems);
