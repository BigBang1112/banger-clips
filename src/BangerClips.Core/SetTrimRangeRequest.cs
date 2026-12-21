namespace BangerClips.Core;

public sealed record SetTrimRangeRequest(Guid ClipId, TrimRange Range);
