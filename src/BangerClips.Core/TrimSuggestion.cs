namespace BangerClips.Core;

public sealed record TrimSuggestion(
    TrimRange RequestedRange,
    TrimRange EffectiveRange,
    string Reason,
    long? EstimatedSavingsBytes);
