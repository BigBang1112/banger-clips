using BangerClips.Core.Media;

namespace BangerClips.Core.Exports;

/// <summary>What an export will produce, shown to the user before they approve it.</summary>
/// <param name="EffectiveRange">
/// The footage the export keeps. A stream copy starts at the keyframe at or before the requested start, so it never
/// cuts into the selection; re-encoding keeps this range exactly.
/// </param>
/// <param name="EstimatedBytes">The expected size, or null when it depends on how well the footage encodes.</param>
/// <param name="DroppedStreams">Source tracks the export cannot keep, such as subtitles.</param>
public sealed record ExportPlan(
    ExportRequest Request,
    TrimRange EffectiveRange,
    ExportMethod Method,
    long? EstimatedBytes,
    IReadOnlyList<MediaStreamInfo> DroppedStreams)
{
    public long EarlyStartMilliseconds => Request.Range.StartMilliseconds - EffectiveRange.StartMilliseconds;
}
