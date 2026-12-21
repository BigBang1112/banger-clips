using System.Globalization;
using BangerClips.Core.Media;

namespace BangerClips.Core.Cleanup;

/// <summary>Suggests cutting inactive footage from the start and end of a clip, and nothing when unsure.</summary>
public static class TrimAdvisor
{
    /// <summary>How much of each end is analyzed; clips up to twice as long are analyzed whole.</summary>
    public const long WindowMilliseconds = 20_000;

    // Footage counts as inactive only where every available signal agrees, a short margin is kept next to the
    // activity, and cuts that would save little are left out.
    private const long BufferMilliseconds = 500;
    private const long SmallestCutMilliseconds = 1_000;
    private const long SmallestKeptMilliseconds = 1_000;
    private const long GapToleranceMilliseconds = 100;

    public static IReadOnlyList<TrimRange> Windows(long durationMilliseconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(durationMilliseconds);
        return durationMilliseconds <= 2 * WindowMilliseconds
            ? [new TrimRange(0, durationMilliseconds)]
            : [new TrimRange(0, WindowMilliseconds), new TrimRange(durationMilliseconds - WindowMilliseconds, durationMilliseconds)];
    }

    /// <returns>The range to keep, or null when the evidence or the savings are too small to suggest a cut.</returns>
    public static TrimAdvice? Suggest(MediaProbe probe, ActivityScan scan)
    {
        ArgumentNullException.ThrowIfNull(probe);
        ArgumentNullException.ThrowIfNull(scan);
        var duration = probe.DurationMilliseconds;
        var inactive = Inactive(probe, scan);

        var leading = inactive.FirstOrDefault(interval => interval.StartMilliseconds <= GapToleranceMilliseconds);
        var trailing = inactive.LastOrDefault(interval => interval.EndMilliseconds >= duration - GapToleranceMilliseconds);
        var start = leading.EndMilliseconds - BufferMilliseconds >= SmallestCutMilliseconds ? leading.EndMilliseconds - BufferMilliseconds : 0;
        var end = trailing.DurationMilliseconds > 0 && duration - (trailing.StartMilliseconds + BufferMilliseconds) >= SmallestCutMilliseconds
            ? trailing.StartMilliseconds + BufferMilliseconds
            : duration;

        if ((start == 0 && end == duration) || end - start < SmallestKeptMilliseconds)
        {
            return null;
        }

        var reasons = new List<string>();
        if (start > 0)
        {
            reasons.Add($"Inactive for the first {Seconds(leading.EndMilliseconds)} ({Kinds(probe, scan, leading)}).");
        }

        if (end < duration)
        {
            reasons.Add($"Inactive for the last {Seconds(duration - trailing.StartMilliseconds)} ({Kinds(probe, scan, trailing)}).");
        }

        return new TrimAdvice(new TrimRange(start, end), string.Join(' ', reasons));
    }

    private static List<MediaInterval> Inactive(MediaProbe probe, ActivityScan scan)
    {
        var video = Merge([.. scan.Black, .. scan.Frozen]);
        var audio = Merge(scan.Silent);
        if (!probe.HasVideo)
        {
            return audio;
        }

        return probe.HasAudio ? Intersect(video, audio) : video;
    }

    private static List<MediaInterval> Merge(IEnumerable<MediaInterval> intervals)
    {
        var merged = new List<MediaInterval>();
        foreach (var interval in intervals.OrderBy(interval => interval.StartMilliseconds))
        {
            if (merged.Count > 0 && interval.StartMilliseconds <= merged[^1].EndMilliseconds + GapToleranceMilliseconds)
            {
                merged[^1] = merged[^1] with { EndMilliseconds = Math.Max(merged[^1].EndMilliseconds, interval.EndMilliseconds) };
            }
            else
            {
                merged.Add(interval);
            }
        }

        return merged;
    }

    private static List<MediaInterval> Intersect(List<MediaInterval> first, List<MediaInterval> second)
    {
        var overlaps = new List<MediaInterval>();
        foreach (var a in first)
        {
            foreach (var b in second)
            {
                var start = Math.Max(a.StartMilliseconds, b.StartMilliseconds);
                var end = Math.Min(a.EndMilliseconds, b.EndMilliseconds);
                if (end > start)
                {
                    overlaps.Add(new MediaInterval(start, end));
                }
            }
        }

        return Merge(overlaps);
    }

    private static string Kinds(MediaProbe probe, ActivityScan scan, MediaInterval stretch)
    {
        var kinds = new List<string>();
        if (Covers(scan.Black, stretch))
        {
            kinds.Add("black");
        }

        if (Covers(scan.Frozen, stretch))
        {
            kinds.Add("frozen");
        }

        if (probe.HasAudio && Covers(scan.Silent, stretch))
        {
            kinds.Add("silent");
        }

        return kinds.Count > 0 ? string.Join(", ", kinds) : "low activity";
    }

    // A detector describes a stretch when it found something across at least half of it.
    private static bool Covers(IReadOnlyList<MediaInterval> found, MediaInterval stretch) =>
        found.Sum(interval => Math.Max(0, Math.Min(interval.EndMilliseconds, stretch.EndMilliseconds) - Math.Max(interval.StartMilliseconds, stretch.StartMilliseconds)))
            * 2 >= stretch.DurationMilliseconds;

    private static string Seconds(long milliseconds) =>
        string.Create(CultureInfo.InvariantCulture, $"{milliseconds / 1000d:0.0} s");
}
