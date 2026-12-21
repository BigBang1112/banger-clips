using System.Globalization;

namespace BangerClips.Core.Jobs;

public static class FfmpegJobs
{
    public const string ProbeOutput = "probe.json";
    public const string KeyframesOutput = "keyframes.json";

    /// <summary>How far before the start <see cref="Keyframes"/> looks; most recordings place keyframes far closer.</summary>
    public const long KeyframeSearchMilliseconds = 10_000;

    // Precise cuts and size limits decode and re-encode the video. CRF 18 looks like the source to most viewers, and
    // the faster preset keeps WebAssembly encodes of long clips practical.
    private const string VideoEncoder = "libx264";
    private const string VideoPreset = "faster";
    private const string VideoQuality = "18";

    // Conservative on purpose: black means nearly every pixel is near black for half a second; frozen means the picture
    // changes by less than -50 dB for a second, which still counts a paused game or a static menu; silence is
    // below -50 dB for a second, quieter than room tone.
    private const string VideoDetectors = "scale=160:-2,blackdetect=d=0.5:pic_th=0.98:pix_th=0.10,freezedetect=n=-50dB:d=1";
    private const string AudioDetector = "silencedetect=n=-50dB:d=1";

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
    /// Lists the video packets from up to <see cref="KeyframeSearchMilliseconds"/> before <paramref name="startMilliseconds"/>
    /// to just after it, or from the beginning, reading only that part of the file.
    /// </summary>
    /// <param name="videoStreamIndex">The stream whose keyframes decide where a stream copy can start.</param>
    public static FfmpegJob Keyframes(
        decimal sourceStartSeconds,
        int videoStreamIndex,
        long startMilliseconds,
        bool fromBeginning)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(videoStreamIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(startMilliseconds);

        // Packet times are absolute, so the window is offset by the container's first timestamp.
        var start = sourceStartSeconds + (startMilliseconds / 1000m);
        var from = fromBeginning ? sourceStartSeconds : start - (KeyframeSearchMilliseconds / 1000m);
        var interval = $"{Seconds(Math.Max(0, from))}%{Seconds(start + 0.001m)}";
        return new FfmpegJob(FfmpegTool.Ffprobe,
        [
            JobArgument.Literal("-v"), JobArgument.Literal("error"),
            JobArgument.Literal("-select_streams"), JobArgument.Literal(videoStreamIndex.ToString(CultureInfo.InvariantCulture)),
            JobArgument.Literal("-show_entries"), JobArgument.Literal("packet=pts_time,flags"),
            JobArgument.Literal("-read_intervals"), JobArgument.Literal(interval),
            JobArgument.Literal("-print_format"), JobArgument.Literal("json"),
            JobArgument.Input(),
            JobArgument.Literal("-o"), JobArgument.TextOutput(KeyframesOutput)
        ]);
    }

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

        AddOutput(arguments, outputName);
        return new FfmpegJob(FfmpegTool.Ffmpeg, arguments);
    }

    /// <summary>
    /// Re-encodes the video of the range with H.264, starting and ending exactly on the requested frames. Seeking the
    /// input decodes from the keyframe before the start and drops the frames before it.
    /// </summary>
    public static FfmpegJob Encode(TrimRange range, string outputName, EncodeSettings settings)
    {
        ArgumentNullException.ThrowIfNull(range);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputName);
        ArgumentNullException.ThrowIfNull(settings);

        List<JobArgument> arguments = [JobArgument.Literal("-hide_banner")];
        AddThreads(arguments, settings.Threads);
        arguments.AddRange(
        [
            JobArgument.Literal("-ss"), JobArgument.Literal(Timestamps.ToSecondsArgument(range.StartMilliseconds)),
            JobArgument.Literal("-i"), JobArgument.Input(),
            JobArgument.Literal("-t"), JobArgument.Literal(Timestamps.ToSecondsArgument(range.DurationMilliseconds)),
            // Capital V leaves out cover art, which the video encoder would turn into a one-frame stream.
            JobArgument.Literal("-map"), JobArgument.Literal("0:V?"),
            JobArgument.Literal("-map"), JobArgument.Literal("0:a?"),
            JobArgument.Literal("-c:v"), JobArgument.Literal(VideoEncoder),
            JobArgument.Literal("-preset"), JobArgument.Literal(VideoPreset),
            JobArgument.Literal("-crf"), JobArgument.Literal(VideoQuality)
        ]);

        if (settings.VideoMaxBitrate is { } videoBitrate)
        {
            // The ceiling keeps CRF's quality wherever it fits and limits the average where it doesn't; a one-second
            // buffer keeps short clips from overshooting by much.
            var bitrate = videoBitrate.ToString(CultureInfo.InvariantCulture);
            arguments.AddRange(
            [
                JobArgument.Literal("-maxrate"), JobArgument.Literal(bitrate),
                JobArgument.Literal("-bufsize"), JobArgument.Literal(bitrate)
            ]);
        }

        AddThreads(arguments, settings.Threads);
        arguments.AddRange([JobArgument.Literal("-fps_mode"), JobArgument.Literal("passthrough")]);
        arguments.AddRange(settings.AudioBitrate is { } audioBitrate
            ?
            [
                JobArgument.Literal("-c:a"), JobArgument.Literal("aac"),
                JobArgument.Literal("-b:a"), JobArgument.Literal(audioBitrate.ToString(CultureInfo.InvariantCulture))
            ]
            : [JobArgument.Literal("-c:a"), JobArgument.Literal("copy")]);
        arguments.AddRange([JobArgument.Literal("-map_metadata"), JobArgument.Literal("0")]);

        AddOutput(arguments, outputName);
        return new FfmpegJob(FfmpegTool.Ffmpeg, arguments);
    }

    /// <summary>
    /// Decodes a window of the main video and first audio stream and logs where they are black, frozen, or silent.
    /// The video is scaled down first: the detectors average over the picture, so detail only costs time.
    /// </summary>
    public static FfmpegJob DetectInactivity(TrimRange window, bool hasVideo, bool hasAudio, int? threads)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (!hasVideo && !hasAudio)
        {
            throw new ArgumentException("Detection needs a video or audio stream.", nameof(hasVideo));
        }

        // The detectors report at the info level. ffmpeg.wasm keeps the level an earlier FFprobe run set, such as
        // "error", so the job sets its own.
        List<JobArgument> arguments =
        [
            JobArgument.Literal("-hide_banner"), JobArgument.Literal("-nostats"),
            JobArgument.Literal("-loglevel"), JobArgument.Literal("info")
        ];
        AddThreads(arguments, threads);
        arguments.AddRange(
        [
            JobArgument.Literal("-ss"), JobArgument.Literal(Timestamps.ToSecondsArgument(window.StartMilliseconds)),
            JobArgument.Literal("-i"), JobArgument.Input(),
            JobArgument.Literal("-t"), JobArgument.Literal(Timestamps.ToSecondsArgument(window.DurationMilliseconds))
        ]);

        if (hasVideo)
        {
            arguments.AddRange(
            [
                JobArgument.Literal("-map"), JobArgument.Literal("0:V:0"),
                JobArgument.Literal("-vf"), JobArgument.Literal(VideoDetectors)
            ]);
        }

        if (hasAudio)
        {
            arguments.AddRange(
            [
                JobArgument.Literal("-map"), JobArgument.Literal("0:a:0"),
                JobArgument.Literal("-af"), JobArgument.Literal(AudioDetector)
            ]);
        }

        AddThreads(arguments, threads);
        arguments.AddRange([JobArgument.Literal("-f"), JobArgument.Literal("null"), JobArgument.Literal("-")]);
        return new FfmpegJob(FfmpegTool.Ffmpeg, arguments, KeepsFullLog: true);
    }

    // Placed before the input, the count applies to the decoder; after it, to the encoders.
    private static void AddThreads(List<JobArgument> arguments, int? threads)
    {
        if (threads is { } count)
        {
            arguments.Add(JobArgument.Literal("-threads"));
            arguments.Add(JobArgument.Literal(count.ToString(CultureInfo.InvariantCulture)));
        }
    }

    private static void AddOutput(List<JobArgument> arguments, string outputName)
    {
        // Moves the index to the front, so players and browsers can start the file before reading all of it.
        if (FastStartExtensions.Contains(Path.GetExtension(outputName), StringComparer.OrdinalIgnoreCase))
        {
            arguments.Add(JobArgument.Literal("-movflags"));
            arguments.Add(JobArgument.Literal("+faststart"));
        }

        arguments.Add(JobArgument.FileOutput(outputName));
    }

    private static string Seconds(decimal seconds) => seconds.ToString("0.######", CultureInfo.InvariantCulture);
}
