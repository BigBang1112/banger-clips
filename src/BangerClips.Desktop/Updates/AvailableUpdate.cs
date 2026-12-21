namespace BangerClips.Desktop.Updates;

/// <param name="NotesMarkdown">The release notes, when the release has any.</param>
/// <param name="IsDelta">Whether only the changes since the installed version are downloaded.</param>
internal sealed record AvailableUpdate(string Version, string? NotesMarkdown, bool IsDelta);
