namespace BangerClips.Desktop.Bridge;

/// <param name="RelativePath">Where under the destination folder to save, with forward slashes.</param>
internal sealed record SaveToPayload(string Id, string RelativePath);
