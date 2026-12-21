using BangerClips.Core.Jobs;
using BangerClips.Core.Tests.Support;
using TUnit.Assertions.Enums;

namespace BangerClips.Core.Tests.Unit;

[UnitTest]
public sealed class FfmpegJobsTests
{
    private static string[] CommandLine(FfmpegJob job) =>
        job.Arguments.Select(argument => argument.Kind switch
        {
            JobArgumentKind.Literal => argument.Value,
            JobArgumentKind.Input => "<input>",
            _ => $"<{argument.Value}>"
        }).ToArray();

    [Test]
    public async Task Probe_Always_WritesJsonFormatAndStreamsToTextOutput()
    {
        // Act
        var job = FfmpegJobs.Probe();

        // Assert
        await Assert.That(job.Tool).IsEqualTo(FfmpegTool.Ffprobe);
        await Assert.That(CommandLine(job)).IsEquivalentTo(
            ["-v", "error", "-print_format", "json", "-show_format", "-show_streams", "<input>", "-o", "<probe.json>"], CollectionOrdering.Matching);
        await Assert.That(job.TextOutputs).IsEquivalentTo([FfmpegJobs.ProbeOutput]);
        await Assert.That(job.FileOutputs).IsEmpty();
    }

    [Test]
    public async Task StreamCopyTrim_Mp4Output_SeeksInputCopiesStreamsAndMovesIndexToFront()
    {
        // Arrange
        var range = new TrimRange(1_250, 4_000);

        // Act
        var job = FfmpegJobs.StreamCopyTrim(range, "export.mp4");

        // Assert
        await Assert.That(job.Tool).IsEqualTo(FfmpegTool.Ffmpeg);
        await Assert.That(CommandLine(job)).IsEquivalentTo(
        [
            "-hide_banner", "-ss", "1.250", "-i", "<input>", "-t", "2.750",
            "-map", "0:v?", "-map", "0:a?", "-c", "copy", "-map_metadata", "0", "-avoid_negative_ts", "make_zero",
            "-movflags", "+faststart", "<export.mp4>"
        ], CollectionOrdering.Matching);
        await Assert.That(job.FileOutputs).IsEquivalentTo(["export.mp4"]);
        await Assert.That(job.TextOutputs).IsEmpty();
    }

    [Test]
    public async Task StreamCopyTrim_MatroskaOutput_LeavesOutMp4Flags()
    {
        // Act
        var job = FfmpegJobs.StreamCopyTrim(new TrimRange(0, 1_000), "export.mkv");

        // Assert
        await Assert.That(CommandLine(job)).DoesNotContain("-movflags");
        await Assert.That(CommandLine(job)[^1]).IsEqualTo("<export.mkv>");
    }

    [Test]
    [Arguments("")]
    [Arguments(" ")]
    public async Task StreamCopyTrim_BlankOutputName_ThrowsArgumentException(string outputName)
    {
        // Act & Assert
        await Assert.That(() => FfmpegJobs.StreamCopyTrim(new TrimRange(0, 1_000), outputName)).Throws<ArgumentException>();
    }

    [Test]
    public async Task JobArgumentFactories_EachKind_SetKindAndValue()
    {
        // Act
        var literal = JobArgument.Literal("-y");
        var input = JobArgument.Input();
        var text = JobArgument.TextOutput("probe.json");
        var file = JobArgument.FileOutput("clip.mp4");

        // Assert
        await Assert.That(literal).IsEqualTo(new JobArgument(JobArgumentKind.Literal, "-y"));
        await Assert.That(input).IsEqualTo(new JobArgument(JobArgumentKind.Input, string.Empty));
        await Assert.That(text).IsEqualTo(new JobArgument(JobArgumentKind.TextOutput, "probe.json"));
        await Assert.That(file).IsEqualTo(new JobArgument(JobArgumentKind.FileOutput, "clip.mp4"));
    }

    [Test]
    [Arguments(0, true)]
    [Arguments(1, false)]
    public async Task Succeeded_ExitCode_ReflectsZeroExit(int exitCode, bool expected)
    {
        // Act
        var result = new JobResult(exitCode, new Dictionary<string, string>(), [], string.Empty);

        // Assert
        await Assert.That(result.Succeeded).IsEqualTo(expected);
    }

    [Test]
    public async Task Keyframes_StartLaterThanTheSearchWindow_ReadsOnlyTheWindowOfTheVideoStream()
    {
        // Act
        var job = FfmpegJobs.Keyframes(sourceStartSeconds: 0.5m, videoStreamIndex: 2, startMilliseconds: 61_250, fromBeginning: false);

        // Assert
        await Assert.That(job.Tool).IsEqualTo(FfmpegTool.Ffprobe);
        await Assert.That(CommandLine(job)).IsEquivalentTo(
        [
            "-v", "error", "-select_streams", "2", "-show_entries", "packet=pts_time,flags",
            "-read_intervals", "51.75%61.751", "-print_format", "json", "<input>", "-o", "<keyframes.json>"
        ], CollectionOrdering.Matching);
        await Assert.That(job.TextOutputs).IsEquivalentTo([FfmpegJobs.KeyframesOutput]);
    }

    [Test]
    [Arguments(false, 3_000L, "0%3.001")]
    [Arguments(true, 61_250L, "0%61.251")]
    public async Task Keyframes_WindowReachingTheBeginning_StartsAtZero(bool fromBeginning, long start, string interval)
    {
        // Act
        var job = FfmpegJobs.Keyframes(0, 0, start, fromBeginning);

        // Assert
        await Assert.That(CommandLine(job)).Contains(interval);
    }

    [Test]
    public async Task Encode_WithoutLimit_EncodesForQualityAndCopiesAudio()
    {
        // Act
        var job = FfmpegJobs.Encode(new TrimRange(1_500, 3_000), "export.mp4", new EncodeSettings(null, null, null));

        // Assert
        await Assert.That(job.Tool).IsEqualTo(FfmpegTool.Ffmpeg);
        await Assert.That(CommandLine(job)).IsEquivalentTo(
        [
            "-hide_banner", "-ss", "1.500", "-i", "<input>", "-t", "1.500",
            "-map", "0:V?", "-map", "0:a?", "-c:v", "libx264", "-preset", "faster", "-crf", "18",
            "-fps_mode", "passthrough", "-c:a", "copy", "-map_metadata", "0",
            "-movflags", "+faststart", "<export.mp4>"
        ], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Encode_WithBudgetAndThreads_CapsTheVideoAndEncodesAudio()
    {
        // Act
        var job = FfmpegJobs.Encode(new TrimRange(0, 2_000), "export.mkv", new EncodeSettings(500_000, 96_000, 4));

        // Assert
        await Assert.That(CommandLine(job)).IsEquivalentTo(
        [
            "-hide_banner", "-threads", "4", "-ss", "0.000", "-i", "<input>", "-t", "2.000",
            "-map", "0:V?", "-map", "0:a?", "-c:v", "libx264", "-preset", "faster", "-crf", "18",
            "-maxrate", "500000", "-bufsize", "500000", "-threads", "4",
            "-fps_mode", "passthrough", "-c:a", "aac", "-b:a", "96000", "-map_metadata", "0", "<export.mkv>"
        ], CollectionOrdering.Matching);
    }

    [Test]
    public async Task DetectInactivity_VideoAndAudio_RunsEveryDetectorOverTheWindowAndKeepsTheLog()
    {
        // Act
        var job = FfmpegJobs.DetectInactivity(new TrimRange(40_000, 60_000), hasVideo: true, hasAudio: true, threads: 2);

        // Assert
        await Assert.That(job.KeepsFullLog).IsTrue();
        await Assert.That(CommandLine(job)).IsEquivalentTo(
        [
            "-hide_banner", "-nostats", "-loglevel", "info", "-threads", "2",
            "-ss", "40.000", "-i", "<input>", "-t", "20.000",
            "-map", "0:V:0", "-vf", "scale=160:-2,blackdetect=d=0.5:pic_th=0.98:pix_th=0.10,freezedetect=n=-50dB:d=1",
            "-map", "0:a:0", "-af", "silencedetect=n=-50dB:d=1",
            "-threads", "2", "-f", "null", "-"
        ], CollectionOrdering.Matching);
    }

    [Test]
    public async Task DetectInactivity_VideoOnly_LeavesOutTheAudioDetector()
    {
        // Act
        var job = FfmpegJobs.DetectInactivity(new TrimRange(0, 5_000), hasVideo: true, hasAudio: false, threads: null);

        // Assert
        await Assert.That(CommandLine(job)).DoesNotContain("-af");
        await Assert.That(CommandLine(job)).DoesNotContain("-threads");
        await Assert.That(job.TextOutputs).IsEmpty();
        await Assert.That(job.FileOutputs).IsEmpty();
    }

    [Test]
    public async Task DetectInactivity_NoStreams_Throws()
    {
        // Act & Assert
        await Assert.That(() => FfmpegJobs.DetectInactivity(new TrimRange(0, 5_000), hasVideo: false, hasAudio: false, threads: null))
            .Throws<ArgumentException>();
    }
}
