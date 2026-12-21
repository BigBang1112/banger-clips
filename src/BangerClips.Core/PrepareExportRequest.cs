namespace BangerClips.Core;

public sealed record PrepareExportRequest(Guid ClipId, RenderMode PreferredMode, long? MaximumBytes);
