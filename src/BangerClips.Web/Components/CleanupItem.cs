using BangerClips.Core;
using BangerClips.Core.Exports;
using BangerClips.Core.Media;
using BangerClips.Web.Interop;

namespace BangerClips.Web.Components;

/// <summary>One clip of a folder cleanup, from analysis through the user's decision to its export.</summary>
public sealed class CleanupItem(ScannedFile file)
{
    public ScannedFile File { get; } = file;

    public CleanupStatus Status { get; set; } = CleanupStatus.Waiting;

    public MediaProbe? Probe { get; set; }

    public TrimSuggestion? Suggestion { get; set; }

    /// <summary>What analysis found, or why the clip failed, worded for the user.</summary>
    public string? Note { get; set; }

    public long StartMilliseconds { get; set; }

    public long EndMilliseconds { get; set; }

    /// <summary>The approved export, planned for the range as it was when approved.</summary>
    public ExportPlan? Plan { get; set; }

    public long? ExportBytes { get; set; }

    public string? SavedPath { get; set; }

    public bool CanReview => Probe is not null && Status is CleanupStatus.Ready or CleanupStatus.NoChange or
        CleanupStatus.Approved or CleanupStatus.Skipped or CleanupStatus.ExportFailed or CleanupStatus.NoSavings;

    public bool KeepsWholeClip => Probe is not null && StartMilliseconds == 0 && EndMilliseconds >= Probe.DurationMilliseconds;

    /// <summary>Where the lossless cut will start, when it is known for the current range.</summary>
    public long? KeptFrom => Plan?.EffectiveRange.StartMilliseconds ??
        (Suggestion is { } suggestion && suggestion.RequestedRange == new TrimRange(StartMilliseconds, EndMilliseconds)
            ? suggestion.EffectiveRange.StartMilliseconds
            : null);

    public long? EstimatedSavings => Plan is { EstimatedBytes: { } estimate }
        ? File.Size - estimate
        : Status is CleanupStatus.Ready && KeptFrom is not null ? Suggestion?.EstimatedSavingsBytes : null;
}
