namespace BangerClips.Web.Interop;

/// <param name="IsDelta">Whether only the changes since the installed version are downloaded.</param>
public sealed record AvailableUpdate(string Version, string? NotesMarkdown, bool IsDelta);
