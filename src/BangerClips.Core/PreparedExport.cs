namespace BangerClips.Core;

public sealed record PreparedExport(Guid ClipId, TrimRange EffectiveRange, RenderMode Mode, long? MaximumBytes);
