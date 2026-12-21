using BangerClips.Core.Cleanup;
using BangerClips.Core.Jobs;
using BangerClips.Core.Media;
using BangerClips.Core.Tests.Support;

namespace BangerClips.Core.Tests.Unit;

[UnitTest]
public sealed class ClipAnalyzerTests
{
    private static readonly MediaStreamInfo Video = new(0, "video", "h264", 160, 90, 30);
    private static readonly MediaStreamInfo Audio = new(1, "audio", "aac", null, null);

    private const string InactiveStart = """
        [blackdetect @ 0x1] black_start:0 black_end:3 black_duration:3
        [silencedetect @ 0x2] silence_start: 0
        [silencedetect @ 0x2] silence_end: 3 | silence_duration: 3
        """;

    private static ScriptedRunner ThenLog(ScriptedRunner runner, string log) =>
        runner.Then((_, _, _) => new JobResult(0, new Dictionary<string, string>(), [], log));

    [Test]
    public async Task AnalyzeAsync_InactiveStart_SuggestsTheLosslessCutAndItsSavings()
    {
        // Arrange
        var runner = new ScriptedRunner().ThenText(FfmpegJobs.ProbeOutput, ProbeJson.Sized(10_000, 100_000, Video, Audio));
        ThenLog(runner, InactiveStart)
            .ThenText(FfmpegJobs.KeyframesOutput, ProbeJson.Packets((2m, true), (2.5m, false)));

        // Act
        var analysis = await new ClipAnalyzer(runner, threads: 2).AnalyzeAsync("clip-id", "clip.mp4", CancellationToken.None);

        // Assert
        await Assert.That(analysis.Suggestion?.RequestedRange).IsEqualTo(new TrimRange(2_500, 10_000));
        await Assert.That(analysis.Suggestion?.EffectiveRange).IsEqualTo(new TrimRange(2_000, 10_000));
        await Assert.That(analysis.Suggestion?.EstimatedSavingsBytes).IsEqualTo(20_000);
        await Assert.That(analysis.Summary).IsEqualTo("Inactive for the first 3.0 s (black, silent).");
        await Assert.That(runner.Calls[1].Job.KeepsFullLog).IsTrue();
        await Assert.That(runner.Calls.Select(call => call.InputId)).IsEquivalentTo(["clip-id", "clip-id", "clip-id"]);
    }

    [Test]
    public async Task AnalyzeAsync_LongClip_AnalyzesBothEndsAndCombinesThem()
    {
        // Arrange
        var runner = new ScriptedRunner().ThenText(FfmpegJobs.ProbeOutput, ProbeJson.Sized(60_000, 600_000, Video, Audio));
        ThenLog(runner, string.Empty);
        ThenLog(runner, """
            [freezedetect @ 0x1] lavfi.freezedetect.freeze_start: 15
            [silencedetect @ 0x2] silence_start: 15
            """);

        // Act
        var analysis = await new ClipAnalyzer(runner).AnalyzeAsync("clip-id", "clip.mp4", CancellationToken.None);

        // Assert
        await Assert.That(analysis.Suggestion?.EffectiveRange).IsEqualTo(new TrimRange(0, 55_500));
        await Assert.That(analysis.Summary).IsEqualTo("Inactive for the last 5.0 s (frozen, silent).");
        await Assert.That(runner.Calls.Count).IsEqualTo(3);
    }

    [Test]
    public async Task AnalyzeAsync_NothingInactive_ExplainsThatNothingWasFound()
    {
        // Arrange
        var runner = new ScriptedRunner().ThenText(FfmpegJobs.ProbeOutput, ProbeJson.Sized(10_000, 100_000, Video, Audio));
        ThenLog(runner, string.Empty);

        // Act
        var analysis = await new ClipAnalyzer(runner).AnalyzeAsync("clip-id", "clip.mp4", CancellationToken.None);

        // Assert
        await Assert.That(analysis.Suggestion).IsNull();
        await Assert.That(analysis.Summary).IsEqualTo("No inactive footage found at the start or end.");
    }

    [Test]
    public async Task AnalyzeAsync_OnlyKeyframeAtTheStart_ExplainsThatACutWouldSaveNothing()
    {
        // Arrange
        var runner = new ScriptedRunner().ThenText(FfmpegJobs.ProbeOutput, ProbeJson.Sized(10_000, 100_000, Video, Audio));
        ThenLog(runner, InactiveStart)
            .ThenText(FfmpegJobs.KeyframesOutput, ProbeJson.Packets((0m, true), (2.5m, false)));

        // Act
        var analysis = await new ClipAnalyzer(runner).AnalyzeAsync("clip-id", "clip.mp4", CancellationToken.None);

        // Assert
        await Assert.That(analysis.Suggestion).IsNull();
        await Assert.That(analysis.Summary).IsEqualTo("The inactive footage is too short to save space with a lossless cut.");
    }

    [Test]
    public async Task AnalyzeAsync_ProbeFails_ReportsAnUnreadableVideo()
    {
        // Arrange
        var runner = new ScriptedRunner().ThenExit(1);

        // Act & Assert
        var exception = await Assert.That(() => new ClipAnalyzer(runner).AnalyzeAsync("clip-id", "clip.mp4", CancellationToken.None).AsTask())
            .Throws<InvalidDataException>();
        await Assert.That(exception?.Message).IsEqualTo("It could not be read as a video (FFprobe exit code 1).");
    }

    [Test]
    public async Task AnalyzeAsync_EmptyProbe_ReportsAnUnreadableVideo()
    {
        // Arrange
        var runner = new ScriptedRunner().ThenText(FfmpegJobs.ProbeOutput, "{}");

        // Act & Assert
        var exception = await Assert.That(() => new ClipAnalyzer(runner).AnalyzeAsync("clip-id", "clip.mp4", CancellationToken.None).AsTask())
            .Throws<InvalidDataException>();
        await Assert.That(exception?.Message).StartsWith("It could not be read as a video. ");
    }

    [Test]
    public async Task AnalyzeAsync_AudioOnly_ReportsThatThereIsNoVideo()
    {
        // Arrange
        var runner = new ScriptedRunner().ThenText(FfmpegJobs.ProbeOutput, ProbeJson.Sized(10_000, 100_000, Audio));

        // Act & Assert
        var exception = await Assert.That(() => new ClipAnalyzer(runner).AnalyzeAsync("clip-id", "clip.mp3", CancellationToken.None).AsTask())
            .Throws<InvalidDataException>();
        await Assert.That(exception?.Message).IsEqualTo("It has no video stream.");
    }

    [Test]
    public async Task AnalyzeAsync_DetectionFails_ReportsTheExitCode()
    {
        // Arrange
        var runner = new ScriptedRunner().ThenText(FfmpegJobs.ProbeOutput, ProbeJson.Sized(10_000, 100_000, Video, Audio)).ThenExit(69);

        // Act & Assert
        var exception = await Assert.That(() => new ClipAnalyzer(runner).AnalyzeAsync("clip-id", "clip.mp4", CancellationToken.None).AsTask())
            .Throws<InvalidDataException>();
        await Assert.That(exception?.Message).IsEqualTo("Its footage could not be analyzed (FFmpeg exit code 69).");
    }

    [Test]
    public async Task AnalyzeAsync_ZeroLengthClip_IsTooShortToTrim()
    {
        // Arrange
        var runner = new ScriptedRunner().ThenText(FfmpegJobs.ProbeOutput, ProbeJson.Sized(0, 1_000, Video));

        // Act
        var analysis = await new ClipAnalyzer(runner).AnalyzeAsync("clip-id", "clip.mp4", CancellationToken.None);

        // Assert
        await Assert.That(analysis.Suggestion).IsNull();
        await Assert.That(analysis.Summary).IsEqualTo("It is too short to trim.");
    }
}
