using System.Globalization;
using System.Text.RegularExpressions;

namespace BangerClips.Core.Media;

/// <summary>Reads the log lines of <c>blackdetect</c>, <c>freezedetect</c>, and <c>silencedetect</c>.</summary>
public static partial class ActivityLog
{
    [GeneratedRegex(@"black_start:\s*(?<start>-?[\d.]+(?:e[-+]?\d+)?)\s+black_end:\s*(?<end>-?[\d.]+(?:e[-+]?\d+)?)")]
    private static partial Regex BlackLine();

    [GeneratedRegex(@"freeze_(?<edge>start|end):\s*(?<time>-?[\d.]+(?:e[-+]?\d+)?)")]
    private static partial Regex FreezeLine();

    [GeneratedRegex(@"silence_(?<edge>start|end):\s*(?<time>-?[\d.]+(?:e[-+]?\d+)?)")]
    private static partial Regex SilenceLine();

    /// <param name="window">The part of the clip the job decoded; the filters count time from its start.</param>
    public static ActivityScan Parse(string log, TrimRange window)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(window);

        var black = new List<MediaInterval>();
        var frozen = new List<MediaInterval>();
        var silent = new List<MediaInterval>();
        decimal? freezeStart = null;
        decimal? silenceStart = null;

        foreach (var line in log.Split('\n'))
        {
            if (BlackLine().Match(line) is { Success: true } blackMatch)
            {
                Add(black, Seconds(blackMatch, "start"), Seconds(blackMatch, "end"), window);
            }
            else if (FreezeLine().Match(line) is { Success: true } freezeMatch)
            {
                Track(frozen, ref freezeStart, freezeMatch, window);
            }
            else if (SilenceLine().Match(line) is { Success: true } silenceMatch)
            {
                Track(silent, ref silenceStart, silenceMatch, window);
            }
        }

        // A stretch still going when the window ends is logged with a start only.
        var windowEnd = window.DurationMilliseconds / 1000m;
        if (freezeStart is { } openFreeze)
        {
            Add(frozen, openFreeze, windowEnd, window);
        }

        if (silenceStart is { } openSilence)
        {
            Add(silent, openSilence, windowEnd, window);
        }

        return new ActivityScan(black, frozen, silent);
    }

    private static void Track(List<MediaInterval> intervals, ref decimal? start, Match match, TrimRange window)
    {
        var time = Seconds(match, "time");
        if (match.Groups["edge"].Value == "start")
        {
            start = time;
        }
        else if (start is { } opened)
        {
            Add(intervals, opened, time, window);
            start = null;
        }
    }

    private static void Add(List<MediaInterval> intervals, decimal start, decimal end, TrimRange window)
    {
        var from = window.StartMilliseconds + Math.Clamp(ToMilliseconds(start), 0, window.DurationMilliseconds);
        var to = window.StartMilliseconds + Math.Clamp(ToMilliseconds(end), 0, window.DurationMilliseconds);
        if (to > from)
        {
            intervals.Add(new MediaInterval(from, to));
        }
    }

    private static long ToMilliseconds(decimal seconds) => (long)decimal.Round(seconds * 1000, MidpointRounding.AwayFromZero);

    // FFmpeg prints these times with %.6g, so very small ones come out in exponent form, such as 1e-05.
    private static decimal Seconds(Match match, string group) =>
        decimal.Parse(match.Groups[group].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
}
