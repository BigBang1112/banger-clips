namespace BangerClips.Core.Jobs;

public static class FfmpegJobs
{
    public const string ProbeOutput = "probe.json";

    private static readonly string[] FastStartExtensions = [".mp4", ".m4v", ".mov"];

    public static FfmpegJob Probe() => new(FfmpegTool.Ffprobe,
    [
        JobArgument.Literal("-v"), JobArgument.Literal("error"),
        JobArgument.Literal("-print_format"), JobArgument.Literal("json"),
        JobArgument.Literal("-show_format"),
        JobArgument.Literal("-show_streams"),
        JobArgument.Input(),
        JobArgument.Literal("-o"), JobArgument.TextOutput(ProbeOutput)
    ]);

    /// <summary>
    /// Copies the packets of the range without re-encoding. Seeking the input lands on the keyframe at or before the
    /// start, so the export can begin a little early but never cuts into the selected footage.
    /// </summary>
    public static FfmpegJob StreamCopyTrim(TrimRange range, string outputName)
    {
        ArgumentNullException.ThrowIfNull(range);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputName);

        List<JobArgument> arguments =
        [
            JobArgument.Literal("-hide_banner"),
            JobArgument.Literal("-ss"), JobArgument.Literal(Timestamps.ToSecondsArgument(range.StartMilliseconds)),
            JobArgument.Literal("-i"), JobArgument.Input(),
            JobArgument.Literal("-t"), JobArgument.Literal(Timestamps.ToSecondsArgument(range.DurationMilliseconds)),
            JobArgument.Literal("-map"), JobArgument.Literal("0:v?"),
            JobArgument.Literal("-map"), JobArgument.Literal("0:a?"),
            JobArgument.Literal("-c"), JobArgument.Literal("copy"),
            JobArgument.Literal("-map_metadata"), JobArgument.Literal("0"),
            JobArgument.Literal("-avoid_negative_ts"), JobArgument.Literal("make_zero")
        ];

        if (FastStartExtensions.Contains(Path.GetExtension(outputName), StringComparer.OrdinalIgnoreCase))
        {
            arguments.Add(JobArgument.Literal("-movflags"));
            arguments.Add(JobArgument.Literal("+faststart"));
        }

        arguments.Add(JobArgument.FileOutput(outputName));
        return new FfmpegJob(FfmpegTool.Ffmpeg, arguments);
    }
}
