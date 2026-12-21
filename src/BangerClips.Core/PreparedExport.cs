using BangerClips.Core.Exports;

namespace BangerClips.Core;

/// <param name="EffectiveRange">What the export keeps, which starts earlier than the draft for a lossless cut between keyframes.</param>
/// <param name="EstimatedBytes">The expected size, when it can be estimated before rendering.</param>
public sealed record PreparedExport(
    Guid ClipId,
    TrimRange EffectiveRange,
    CutMode Mode,
    long? MaximumBytes,
    ExportMethod Method,
    long? EstimatedBytes);
