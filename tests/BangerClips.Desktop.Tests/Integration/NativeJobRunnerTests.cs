using BangerClips.Core;
using BangerClips.Core.Jobs;
using BangerClips.Core.Media;
using BangerClips.Desktop.Ffmpeg;
using BangerClips.Desktop.Files;
using BangerClips.Desktop.Tests.Support;

namespace BangerClips.Desktop.Tests.Integration;

[IntegrationTest]
public sealed class NativeJobRunnerTests
{
    // Reads the input at its own speed and loops it, so the job runs until it is cancelled.
    private static readonly FfmpegJob EndlessJob = new(FfmpegTool.Ffmpeg,
    [
        JobArgument.Literal("-re"), JobArgument.Literal("-stream_loop"), JobArgument.Literal("-1"),
        JobArgument.Literal("-i"), JobArgument.Input(),
        JobArgument.Literal("-f"), JobArgument.Literal("null"), JobArgument.FileOutput("discard.null")
    ]);

    [Test]
    public async Task ProbeReadsFixture(CancellationToken cancellationToken)
    {
        var grants = new FileGrants();
        using var exports = new ExportStore();
        using var runner = new NativeJobRunner(FfmpegTools.Bundled, grants, exports);

        var result = await runner.RunAsync(FfmpegJobs.Probe(), grants.Grant(Fixtures.Sample).Id, null, cancellationToken);
        var probe = MediaProbe.Parse(result.TextOutputs[FfmpegJobs.ProbeOutput]);

        await Assert.That(result.ExitCode).IsEqualTo(0);
        // FFmpeg 8 hides the AAC encoder delay through the edit list and reads 4.000 s; the 5.1 wasm cores read 4.022 s.
        await Assert.That(probe.DurationMilliseconds).IsBetween(4_000, 4_030);
        await Assert.That(probe.Streams).IsEquivalentTo(
        [
            new MediaStreamInfo(0, "video", "h264", 320, 180, 30),
            new MediaStreamInfo(1, "audio", "aac", null, null)
        ]);
    }

    [Test]
    public async Task StreamCopyTrimKeepsTheRangeFromItsKeyframe(CancellationToken cancellationToken)
    {
        var grants = new FileGrants();
        using var exports = new ExportStore();
        using var runner = new NativeJobRunner(FfmpegTools.Bundled, grants, exports);
        var reports = new List<TimeSpan>();

        var result = await runner.RunAsync(
            FfmpegJobs.StreamCopyTrim(new TrimRange(1_000, 3_000), "export.mp4"),
            grants.Grant(Fixtures.Sample).Id,
            new InlineReport(reports.Add),
            cancellationToken);

        await Assert.That(result.ExitCode).IsEqualTo(0);
        await Assert.That(result.Files.Count).IsEqualTo(1);
        await Assert.That(exports.TryGet(result.Files[0].Id, out var exported)).IsTrue();
        await Assert.That(new FileInfo(exported!).Length).IsEqualTo(result.Files[0].Bytes);
        await Assert.That(reports).IsNotEmpty();

        var probe = await runner.RunAsync(FfmpegJobs.Probe(), grants.Grant(exported!).Id, null, cancellationToken);
        var exportedProbe = MediaProbe.Parse(probe.TextOutputs[FfmpegJobs.ProbeOutput]);

        // Stream copy starts on the keyframe at 1 s and keeps whole packets, so it never ends before 3 s.
        await Assert.That(exportedProbe.DurationMilliseconds).IsBetween(2_000, 2_500);
        await Assert.That(exportedProbe.HasVideo && exportedProbe.HasAudio).IsTrue();
    }

    [Test]
    public async Task CancellingEndsFfmpegAndLeavesRunnerUsable(CancellationToken cancellationToken)
    {
        var grants = new FileGrants();
        using var exports = new ExportStore();
        using var runner = new NativeJobRunner(FfmpegTools.Bundled, grants, exports);
        var input = grants.Grant(Fixtures.Sample).Id;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellation = new CancellationTokenSource();

        var running = runner.RunAsync(EndlessJob, input, new InlineReport(_ => started.TrySetResult()), cancellation.Token).AsTask();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
        await cancellation.CancelAsync();

        await Assert.That(() => running.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken))
            .Throws<OperationCanceledException>();

        var next = await runner.RunAsync(FfmpegJobs.Probe(), input, null, cancellationToken);
        await Assert.That(next.ExitCode).IsEqualTo(0);
    }

    [Test]
    public async Task UnreadableInputReportsFailureWithLog(CancellationToken cancellationToken)
    {
        var grants = new FileGrants();
        using var exports = new ExportStore();
        using var runner = new NativeJobRunner(FfmpegTools.Bundled, grants, exports);
        var notVideo = Path.Combine(Path.GetTempPath(), $"bangerclips-test-{Guid.NewGuid():N}.mp4");
        await File.WriteAllTextAsync(notVideo, "not a video", cancellationToken);
        try
        {
            var result = await runner.RunAsync(
                FfmpegJobs.StreamCopyTrim(new TrimRange(0, 1_000), "export.mp4"),
                grants.Grant(notVideo).Id,
                null,
                cancellationToken);

            await Assert.That(result.ExitCode).IsNotEqualTo(0);
            await Assert.That(result.Files).IsEmpty();
            await Assert.That(result.Log).IsNotEmpty();
        }
        finally
        {
            File.Delete(notVideo);
        }
    }
}
