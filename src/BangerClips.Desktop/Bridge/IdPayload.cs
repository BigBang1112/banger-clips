namespace BangerClips.Desktop.Bridge;

/// <param name="FileName">The suggested name when saving an export.</param>
internal sealed record IdPayload(string Id, string? FileName = null);
