namespace BangerClips.Web.Interop;

/// <param name="LastModified">Milliseconds since the Unix epoch.</param>
public sealed record FileState(long Size, long LastModified);
