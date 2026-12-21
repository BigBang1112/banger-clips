using BangerClips.Core.Media;

namespace BangerClips.Core.Cleanup;

/// <param name="Suggestion">The suggested cut, or null when the clip is best left as it is.</param>
/// <param name="Summary">The reason for the suggestion, or why there is none, worded for the user.</param>
public sealed record ClipAnalysis(MediaProbe Probe, TrimSuggestion? Suggestion, string Summary);
