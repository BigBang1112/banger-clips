namespace BangerClips.Core;

public sealed record PrepareExportRequest(Guid ClipId, CutMode PreferredMode, long? MaximumBytes);
