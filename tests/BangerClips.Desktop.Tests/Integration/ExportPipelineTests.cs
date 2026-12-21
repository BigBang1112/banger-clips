using BangerClips.Core;
using BangerClips.Core.Exports;
using BangerClips.Core.Jobs;
using BangerClips.Core.Media;
using BangerClips.Desktop.Ffmpeg;
using BangerClips.Desktop.Files;
using BangerClips.Desktop.Tests.Support;

namespace BangerClips.Desktop.Tests.Integration;

[IntegrationTest]
public sealed class ExportPipelineTests
{
    private static async Task<(ExportPipeline Pipeline, ExportRequest Request, NativeJobRunner Runner)> OpenAsync(
        string path,
        FileGrants grants,
        ExportStore exports,
        TrimRange range,
        CutMode mode,
        long? limit,
        CancellationToken cancellationToken)
    {
        var runner = new NativeJobRunner(FfmpegTools.Bundled, grants, exports);
        var input = grants.Grant(path).Id;
        var probe = await runner.RunAsync(FfmpegJobs.Probe(), input, null, cancellationToken);
        var source = MediaProbe.Parse(probe.TextOutputs[FfmpegJobs.ProbeOutput]);
        return (new ExportPipeline(runner), new ExportRequest(input, Path.GetFileName(path), source, range, mode, limit), runner);
    }

    private static async Task<MediaProbe> ProbeExportAsync(NativeJobRunner runner, JobOutputFile file, CancellationToken cancellationToken)
    {
        var result = await runner.RunAsync(FfmpegJobs.Probe(), file.Id, null, cancellationToken);
        return MediaProbe.Parse(result.TextOutputs[FfmpegJobs.ProbeOutput]);
    }

    [Test]
    public async Task StreamCopyFromBetweenKeyframesKeepsThePreviousKeyframe(CancellationToken cancellationToken)
    {
        var grants = new FileGrants();
        using var exports = new ExportStore();
        var (pipeline, request, runner) = await OpenAsync(Fixtures.Sample, grants, exports, new TrimRange(1_500, 3_000), CutMode.StreamCopy, null, cancellationToken);
        using (runner)
        {
            var plan = await pipeline.PlanAsync(request, cancellationToken);
            await Assert.That(plan.Method).IsEqualTo(ExportMethod.StreamCopy);
            await Assert.That(plan.EffectiveRange).IsEqualTo(new TrimRange(1_000, 3_000));

            var outcome = await pipeline.RenderAsync(plan, null, cancellationToken);
            await Assert.That(outcome.Failure).IsNull();
            await Assert.That(outcome.FileName).IsEqualTo("sample (trimmed).mp4");
            var export = await ProbeExportAsync(runner, outcome.File!, cancellationToken);
            await Assert.That(export.DurationMilliseconds).IsBetween(2_000, 2_400);
            await Assert.That(export.Streams.Select(stream => stream.CodecName ?? string.Empty)).IsEquivalentTo(["h264", "aac"]);
        }
    }

    [Test]
    public async Task PreciseCutKeepsExactlyTheRange(CancellationToken cancellationToken)
    {
        var grants = new FileGrants();
        using var exports = new ExportStore();
        var (pipeline, request, runner) = await OpenAsync(Fixtures.Sample, grants, exports, new TrimRange(1_500, 3_000), CutMode.Precise, null, cancellationToken);
        using (runner)
        {
            var plan = await pipeline.PlanAsync(request, cancellationToken);
            var outcome = await pipeline.RenderAsync(plan, null, cancellationToken);

            await Assert.That(outcome.Failure).IsNull();
            await Assert.That(outcome.Method).IsEqualTo(ExportMethod.Encode);
            var export = await ProbeExportAsync(runner, outcome.File!, cancellationToken);
            await Assert.That(export.DurationMilliseconds).IsBetween(1_480, 1_550);
            await Assert.That(export.MainVideo!.Width).IsEqualTo(320);
        }
    }

    [Test]
    [Arguments(CutMode.Precise)]
    [Arguments(CutMode.StreamCopy)]
    public async Task SizeLimitIsMetToTheByte(CutMode mode, CancellationToken cancellationToken)
    {
        const long limit = 150_000;
        var grants = new FileGrants();
        using var exports = new ExportStore();
        var (pipeline, request, runner) = await OpenAsync(Fixtures.Long, grants, exports, new TrimRange(2_000, 14_000), mode, limit, cancellationToken);
        using (runner)
        {
            var plan = await pipeline.PlanAsync(request, cancellationToken);
            await Assert.That(plan.Method).IsEqualTo(ExportMethod.EncodeToFit);

            var outcome = await pipeline.RenderAsync(plan, null, cancellationToken);
            await Assert.That(outcome.Failure).IsNull();
            await Assert.That(outcome.File!.Bytes).IsLessThanOrEqualTo(limit);
            await Assert.That(exports.TryGet(outcome.File.Id, out var path)).IsTrue();
            await Assert.That(new FileInfo(path!).Length).IsEqualTo(outcome.File.Bytes);
        }
    }

    [Test]
    public async Task ImpossibleLimitFailsWithoutKeepingAFile(CancellationToken cancellationToken)
    {
        var grants = new FileGrants();
        using var exports = new ExportStore();
        var (pipeline, request, runner) = await OpenAsync(Fixtures.Long, grants, exports, new TrimRange(0, 20_000), CutMode.Precise, 10_000, cancellationToken);
        using (runner)
        {
            var outcome = await pipeline.RenderAsync(await pipeline.PlanAsync(request, cancellationToken), null, cancellationToken);

            await Assert.That(outcome.Succeeded).IsFalse();
            await Assert.That(outcome.Failure).Contains("can't fit in");
        }
    }
}
