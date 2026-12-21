namespace BangerClips.Core;

public sealed record PreparedExport(Guid ClipId, TrimRange EffectiveRange, CutMode Mode, long? MaximumBytes);
