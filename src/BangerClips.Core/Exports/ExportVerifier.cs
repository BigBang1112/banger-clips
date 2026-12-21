using System.Globalization;
using BangerClips.Core.Media;

namespace BangerClips.Core.Exports;

/// <summary>Checks a finished export against its plan before the user is offered the file.</summary>
public static class ExportVerifier
{
    // A stream copy ends on whole packets, and B-frame reordering delays the first video frame, so copies run a little
    // past the range: up to a quarter second in the runs measured. Encodes end on the requested frame.
    private const long CopyOverrunMilliseconds = 400;
    private const long EncodeOverrunMilliseconds = 150;
    private const long ShortfallMilliseconds = 100;

    /// <returns>Each problem found, worded for the user; empty when the export is as planned.</returns>
    public static IReadOnlyList<string> Check(ExportPlan plan, ExportMethod method, MediaProbe export, long bytes)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(export);

        var problems = new List<string>();
        var source = plan.Request.Source;
        var expected = plan.EffectiveRange.DurationMilliseconds;
        var frame = source.MainVideo?.FrameRate is > 0 and var rate ? (long)Math.Ceiling(1000 / rate) : 0;
        var shortest = expected - Math.Max(ShortfallMilliseconds, 2 * frame);
        var longest = expected + (method == ExportMethod.StreamCopy ? CopyOverrunMilliseconds : EncodeOverrunMilliseconds);
        if (export.DurationMilliseconds < shortest || export.DurationMilliseconds > longest)
        {
            problems.Add($"The export lasts {Timestamps.Format(export.DurationMilliseconds)}, but the kept range lasts {Timestamps.Format(expected)}.");
        }

        CheckVideo(source, export, method, problems);

        var expectedAudio = source.AudioStreams.Count();
        var actualAudio = export.AudioStreams.Count();
        if (actualAudio != expectedAudio)
        {
            problems.Add($"The export has {Tracks(actualAudio, "audio track")} instead of {expectedAudio}.");
        }
        else if (method == ExportMethod.StreamCopy && !SameCodecs(source.AudioStreams, export.AudioStreams))
        {
            problems.Add("The audio was changed although it was meant to be copied.");
        }

        if (plan.Request.MaximumBytes is { } limit && bytes > limit)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"The export is {bytes:N0} bytes, over the {limit:N0}-byte limit."));
        }

        return problems;
    }

    private static void CheckVideo(MediaProbe source, MediaProbe export, ExportMethod method, List<string> problems)
    {
        var expected = source.VideoStreams.ToArray();
        var actual = export.VideoStreams.ToArray();
        if (actual.Length != expected.Length)
        {
            problems.Add($"The export has {Tracks(actual.Length, "video track")} instead of {expected.Length}.");
            return;
        }

        foreach (var (original, exported) in expected.Zip(actual))
        {
            if (original.Width != exported.Width || original.Height != exported.Height)
            {
                problems.Add($"The video is {exported.Width}×{exported.Height} instead of {original.Width}×{original.Height}.");
            }
        }

        if (method == ExportMethod.StreamCopy && !SameCodecs(expected, actual))
        {
            problems.Add("The video was changed although it was meant to be copied.");
        }
    }

    private static bool SameCodecs(IEnumerable<MediaStreamInfo> source, IEnumerable<MediaStreamInfo> export) =>
        source.Select(stream => stream.CodecName).SequenceEqual(export.Select(stream => stream.CodecName), StringComparer.Ordinal);

    private static string Tracks(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";
}
