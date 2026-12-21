namespace BangerClips.Desktop.Bridge;

/// <param name="LastModified">Milliseconds since the Unix epoch.</param>
internal sealed record FileStateResult(long Size, long LastModified);
