using BangerClips.Core.Exports;
using BangerClips.Core.Jobs;
using BangerClips.Core.Media;
using BangerClips.Core.Tests.Support;

namespace BangerClips.Core.Tests.Unit;

[UnitTest]
public sealed class ExportPipelineTests
{
    private static readonly MediaStreamInfo Video = new(0, "video", "h264", 320, 180, 30);
    private static readonly MediaStreamInfo Audio = new(1, "audio", "aac", null, null);
    private static readonly MediaProbe Source = new("mov,mp4,m4a,3gp,3g2,mj2", 4_000, 120_000, [Video, Audio]);

    private static ExportRequest Request(long start, long end, CutMode mode, long? limit = null, MediaProbe? source = null) =>
        new("source-id", "clip.mp4", source ?? Source, new TrimRange(start, end), mode, limit);

    private static string ExportProbe(long durationMilliseconds) => ProbeJson.For(durationMilliseconds, Video, Audio);

    [Test]
    public async Task PlanAsync_PreciseWithoutLimit_EncodesTheExactRangeWithoutRunningJobs()
    {
        // Arrange
        var runner = new ScriptedRunner();

        // Act
        var plan = await new ExportPipeline(runner).PlanAsync(Request(1_500, 3_000, CutMode.Precise), CancellationToken.None);

        // Assert
        await Assert.That(plan.Method).IsEqualTo(ExportMethod.Encode);
        await Assert.That(plan.EffectiveRange).IsEqualTo(new TrimRange(1_500, 3_000));
        await Assert.That(plan.EstimatedBytes).IsNull();
        await Assert.That(runner.Calls).IsEmpty();
    }

    [Test]
    public async Task PlanAsync_PreciseWithLimit_EncodesToFitAtMostTheLimit()
    {
        // Act
        var plan = await new ExportPipeline(new ScriptedRunner())
            .PlanAsync(Request(0, 2_000, CutMode.Precise, 50_000), CancellationToken.None);

        // Assert
        await Assert.That(plan.Method).IsEqualTo(ExportMethod.EncodeToFit);
        await Assert.That(plan.EstimatedBytes).IsEqualTo(50_000);
    }

    [Test]
    public async Task PlanAsync_CopyFromBetweenKeyframes_StartsAtThePreviousKeyframe()
    {
        // Arrange
        var runner = new ScriptedRunner().ThenText(
            FfmpegJobs.KeyframesOutput,
            ProbeJson.Packets((0m, true), (0.5m, false), (1m, true), (1.4m, false), (2m, true)));

        // Act
        var plan = await new ExportPipeline(runner).PlanAsync(Request(1_500, 3_000, CutMode.StreamCopy), CancellationToken.None);

        // Assert
        await Assert.That(plan.Method).IsEqualTo(ExportMethod.StreamCopy);
        await Assert.That(plan.EffectiveRange).IsEqualTo(new TrimRange(1_000, 3_000));
        await Assert.That(plan.EarlyStartMilliseconds).IsEqualTo(500);
        await Assert.That(plan.EstimatedBytes).IsEqualTo(60_000);
        await Assert.That(runner.Calls.Single().InputId).IsEqualTo("source-id");
    }

    [Test]
    public async Task PlanAsync_CopyFromStart_NeedsNoKeyframeLookup()
    {
        // Arrange
        var runner = new ScriptedRunner();

        // Act
        var plan = await new ExportPipeline(runner).PlanAsync(Request(0, 1_000, CutMode.StreamCopy), CancellationToken.None);

        // Assert
        await Assert.That(plan.EffectiveRange.StartMilliseconds).IsEqualTo(0);
        await Assert.That(runner.Calls).IsEmpty();
    }

    [Test]
    public async Task PlanAsync_NoKeyframeInTheSearchWindow_SearchesFromTheBeginning()
    {
        // Arrange
        var source = Source with { DurationMilliseconds = 60_000, SizeBytes = 6_000_000 };
        var runner = new ScriptedRunner()
            .ThenText(FfmpegJobs.KeyframesOutput, ProbeJson.Packets((25m, false), (30m, false)))
            .ThenText(FfmpegJobs.KeyframesOutput, ProbeJson.Packets((0m, true), (12m, true), (31m, true)));

        // Act
        var plan = await new ExportPipeline(runner).PlanAsync(Request(30_000, 40_000, CutMode.StreamCopy, source: source), CancellationToken.None);

        // Assert
        await Assert.That(plan.EffectiveRange.StartMilliseconds).IsEqualTo(12_000);
        await Assert.That(runner.Calls.Count).IsEqualTo(2);
    }

    [Test]
    public async Task PlanAsync_NoKeyframeAtAll_StartsTheCopyAtTheBeginning()
    {
        // Arrange
        var runner = new ScriptedRunner().ThenText(FfmpegJobs.KeyframesOutput, "{}");

        // Act
        var plan = await new ExportPipeline(runner).PlanAsync(Request(2_000, 3_000, CutMode.StreamCopy), CancellationToken.None);

        // Assert
        await Assert.That(plan.EffectiveRange.StartMilliseconds).IsEqualTo(0);
    }

    [Test]
    public async Task PlanAsync_KeyframeLookupFails_ThrowsInvalidDataException()
    {
        // Arrange
        var runner = new ScriptedRunner().ThenExit(1);

        // Act & Assert
        await Assert.That(async () => await new ExportPipeline(runner).PlanAsync(Request(2_000, 3_000, CutMode.StreamCopy), CancellationToken.None))
            .Throws<InvalidDataException>();
    }

    [Test]
    public async Task PlanAsync_CopyEstimatedOverTheLimit_PlansReencodingTheEffectiveRange()
    {
        // Arrange
        var runner = new ScriptedRunner().ThenText(FfmpegJobs.KeyframesOutput, ProbeJson.Packets((1m, true)));

        // Act
        var plan = await new ExportPipeline(runner).PlanAsync(Request(1_500, 3_000, CutMode.StreamCopy, 40_000), CancellationToken.None);

        // Assert
        await Assert.That(plan.Method).IsEqualTo(ExportMethod.EncodeToFit);
        await Assert.That(plan.EffectiveRange).IsEqualTo(new TrimRange(1_000, 3_000));
        await Assert.That(plan.EstimatedBytes).IsEqualTo(40_000);
    }

    [Test]
    public async Task PlanAsync_SubtitleTrack_ListsItAsDropped()
    {
        // Arrange
        var subtitles = new MediaStreamInfo(2, "subtitle", "mov_text", null, null);
        var source = Source with { Streams = [Video, Audio, subtitles] };

        // Act
        var plan = await new ExportPipeline(new ScriptedRunner()).PlanAsync(Request(0, 1_000, CutMode.Precise, source: source), CancellationToken.None);

        // Assert
        await Assert.That(plan.DroppedStreams).IsEquivalentTo([subtitles]);
    }

    [Test]
    public async Task PlanAsync_RangeBeyondTheVideo_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.That(async () => await new ExportPipeline(new ScriptedRunner()).PlanAsync(Request(0, 5_000, CutMode.Precise), CancellationToken.None))
            .Throws<ArgumentException>();
    }

    [Test]
    public async Task RenderAsync_StreamCopy_CopiesThenVerifiesTheOutput()
    {
        // Arrange
        var runner = new ScriptedRunner()
            .ThenFile(60_000)
            .ThenText(FfmpegJobs.ProbeOutput, ExportProbe(2_150));
        var pipeline = new ExportPipeline(runner);
        var plan = new ExportPlan(Request(1_500, 3_000, CutMode.StreamCopy), new TrimRange(1_000, 3_000), ExportMethod.StreamCopy, 60_000, []);
        var reports = new List<ExportProgress>();

        // Act
        var outcome = await pipeline.RenderAsync(plan, new InlineProgress<ExportProgress>(reports.Add), CancellationToken.None);

        // Assert
        await Assert.That(outcome.Succeeded).IsTrue();
        await Assert.That(outcome.File!.Id).IsEqualTo("output-1");
        await Assert.That(outcome.FileName).IsEqualTo("clip (trimmed).mp4");
        await Assert.That(outcome.Method).IsEqualTo(ExportMethod.StreamCopy);
        await Assert.That(runner.Calls[0].Job.FileOutputs).IsEquivalentTo(["export.mp4"]);
        await Assert.That(runner.Calls[1].InputId).IsEqualTo("output-1");
        await Assert.That(runner.Released).IsEmpty();
        await Assert.That(reports.Select(report => report.Stage)).IsEquivalentTo([ExportStage.Copying, ExportStage.Verifying]);
    }

    [Test]
    public async Task RenderAsync_CopyOverTheLimit_ReleasesItAndEncodesTheApprovedRangeToFit()
    {
        // Arrange
        var runner = new ScriptedRunner()
            .ThenFile(80_000)
            .ThenFile(45_000)
            .ThenText(FfmpegJobs.ProbeOutput, ExportProbe(2_000));
        var plan = new ExportPlan(Request(1_500, 3_000, CutMode.StreamCopy, 50_000), new TrimRange(1_000, 3_000), ExportMethod.StreamCopy, 40_000, []);

        // Act
        var outcome = await new ExportPipeline(runner, encoderThreads: 4).RenderAsync(plan, null, CancellationToken.None);

        // Assert
        await Assert.That(outcome.Succeeded).IsTrue();
        await Assert.That(outcome.Method).IsEqualTo(ExportMethod.EncodeToFit);
        await Assert.That(outcome.EncodeAttempts).IsEqualTo(1);
        await Assert.That(runner.Released).IsEquivalentTo(["output-1"]);
        var encode = runner.Calls[1].Job.Arguments.Select(argument => argument.Value).ToArray();
        await Assert.That(encode).Contains("1.000");
        await Assert.That(encode).Contains("-maxrate");
        await Assert.That(encode).Contains("aac");
        await Assert.That(encode.Count(value => value == "-threads")).IsEqualTo(2);
    }

    [Test]
    public async Task RenderAsync_FirstEncodeOverTheLimit_RetriesWithLessVideoBitrate()
    {
        // Arrange
        var runner = new ScriptedRunner()
            .ThenFile(60_000)
            .ThenFile(49_000)
            .ThenText(FfmpegJobs.ProbeOutput, ExportProbe(2_000));
        var plan = new ExportPlan(Request(1_000, 3_000, CutMode.Precise, 50_000), new TrimRange(1_000, 3_000), ExportMethod.EncodeToFit, 50_000, []);
        var attempts = new List<int>();

        // Act
        var outcome = await new ExportPipeline(runner)
            .RenderAsync(plan, new InlineProgress<ExportProgress>(report => attempts.Add(report.Attempt)), CancellationToken.None);

        // Assert
        await Assert.That(outcome.Succeeded).IsTrue();
        await Assert.That(outcome.EncodeAttempts).IsEqualTo(2);
        await Assert.That(runner.Released).IsEquivalentTo(["output-1"]);
        await Assert.That(MaxRate(runner.Calls[1].Job)).IsLessThan(MaxRate(runner.Calls[0].Job));
        await Assert.That(attempts.Distinct()).IsEquivalentTo([1, 2]);
    }

    [Test]
    public async Task RenderAsync_EveryAttemptOverTheLimit_FailsAndKeepsNothing()
    {
        // Arrange
        var runner = new ScriptedRunner().ThenFile(60_000).ThenFile(59_000).ThenFile(58_000);
        var plan = new ExportPlan(Request(1_000, 3_000, CutMode.Precise, 50_000), new TrimRange(1_000, 3_000), ExportMethod.EncodeToFit, 50_000, []);

        // Act
        var outcome = await new ExportPipeline(runner).RenderAsync(plan, null, CancellationToken.None);

        // Assert
        await Assert.That(outcome.Succeeded).IsFalse();
        await Assert.That(outcome.EncodeAttempts).IsEqualTo(ExportPipeline.MaximumEncodeAttempts);
        await Assert.That(outcome.Failure).Contains("over the");
        await Assert.That(runner.Released).IsEquivalentTo(["output-1", "output-2", "output-3"]);
    }

    [Test]
    public async Task RenderAsync_LimitTooSmallForTheRange_FailsWithoutEncoding()
    {
        // Arrange
        var runner = new ScriptedRunner();
        var plan = new ExportPlan(Request(0, 4_000, CutMode.Precise, 5_000), new TrimRange(0, 4_000), ExportMethod.EncodeToFit, 5_000, []);

        // Act
        var outcome = await new ExportPipeline(runner).RenderAsync(plan, null, CancellationToken.None);

        // Assert
        await Assert.That(outcome.Succeeded).IsFalse();
        await Assert.That(outcome.Failure).Contains("can't fit");
        await Assert.That(runner.Calls).IsEmpty();
    }

    [Test]
    public async Task RenderAsync_PreciseWithoutLimit_EncodesForQualityAndCopiesAudio()
    {
        // Arrange
        var runner = new ScriptedRunner()
            .ThenFile(70_000)
            .ThenText(FfmpegJobs.ProbeOutput, ExportProbe(1_500));
        var plan = new ExportPlan(Request(1_500, 3_000, CutMode.Precise), new TrimRange(1_500, 3_000), ExportMethod.Encode, null, []);

        // Act
        var outcome = await new ExportPipeline(runner).RenderAsync(plan, null, CancellationToken.None);

        // Assert
        await Assert.That(outcome.Succeeded).IsTrue();
        var encode = runner.Calls[0].Job.Arguments.Select(argument => argument.Value).ToArray();
        await Assert.That(encode).DoesNotContain("-maxrate");
        await Assert.That(encode).Contains("copy");
    }

    [Test]
    public async Task RenderAsync_FfmpegFails_ReportsTheExitCodeAndLog()
    {
        // Arrange
        var runner = new ScriptedRunner().ThenExit(1, "Invalid data found");
        var plan = new ExportPlan(Request(0, 1_000, CutMode.StreamCopy), new TrimRange(0, 1_000), ExportMethod.StreamCopy, 30_000, []);

        // Act
        var outcome = await new ExportPipeline(runner).RenderAsync(plan, null, CancellationToken.None);

        // Assert
        await Assert.That(outcome.Succeeded).IsFalse();
        await Assert.That(outcome.Failure).Contains("exit code 1");
        await Assert.That(outcome.Log).IsEqualTo("Invalid data found");
    }

    [Test]
    public async Task RenderAsync_ExportFailsItsChecks_ReleasesItAndReportsTheProblem()
    {
        // Arrange
        var runner = new ScriptedRunner()
            .ThenFile(30_000)
            .ThenText(FfmpegJobs.ProbeOutput, ProbeJson.For(1_000, Video));
        var plan = new ExportPlan(Request(0, 1_000, CutMode.StreamCopy), new TrimRange(0, 1_000), ExportMethod.StreamCopy, 30_000, []);

        // Act
        var outcome = await new ExportPipeline(runner).RenderAsync(plan, null, CancellationToken.None);

        // Assert
        await Assert.That(outcome.Succeeded).IsFalse();
        await Assert.That(outcome.Failure).Contains("0 audio tracks instead of 1");
        await Assert.That(runner.Released).IsEquivalentTo(["output-1"]);
    }

    [Test]
    public async Task RenderAsync_ExportUnreadable_ReleasesItAndReportsTheProblem()
    {
        // Arrange
        var runner = new ScriptedRunner().ThenFile(30_000).ThenText(FfmpegJobs.ProbeOutput, "{}");
        var plan = new ExportPlan(Request(0, 1_000, CutMode.StreamCopy), new TrimRange(0, 1_000), ExportMethod.StreamCopy, 30_000, []);

        // Act
        var outcome = await new ExportPipeline(runner).RenderAsync(plan, null, CancellationToken.None);

        // Assert
        await Assert.That(outcome.Failure).Contains("could not be read back");
        await Assert.That(runner.Released).IsEquivalentTo(["output-1"]);
    }

    [Test]
    public async Task RenderAsync_CancelledWhileVerifying_ReleasesTheExportAndRethrows()
    {
        // Arrange
        var runner = new ScriptedRunner()
            .ThenFile(30_000)
            .Then((_, _, _) => throw new OperationCanceledException());
        var plan = new ExportPlan(Request(0, 1_000, CutMode.StreamCopy), new TrimRange(0, 1_000), ExportMethod.StreamCopy, 30_000, []);

        // Act & Assert
        await Assert.That(async () => await new ExportPipeline(runner).RenderAsync(plan, null, CancellationToken.None))
            .Throws<OperationCanceledException>();
        await Assert.That(runner.Released).IsEquivalentTo(["output-1"]);
    }

    [Test]
    public async Task RenderAsync_WebmSourceReencoded_WritesMatroska()
    {
        // Arrange
        var runner = new ScriptedRunner()
            .ThenFile(70_000)
            .ThenText(FfmpegJobs.ProbeOutput, ExportProbe(1_000));
        var request = Request(0, 1_000, CutMode.Precise) with { SourceName = "clip.webm" };
        var plan = new ExportPlan(request, new TrimRange(0, 1_000), ExportMethod.Encode, null, []);

        // Act
        var outcome = await new ExportPipeline(runner).RenderAsync(plan, null, CancellationToken.None);

        // Assert
        await Assert.That(runner.Calls[0].Job.FileOutputs).IsEquivalentTo(["export.mkv"]);
        await Assert.That(outcome.FileName).IsEqualTo("clip (trimmed).mkv");
    }

    private static long MaxRate(FfmpegJob job)
    {
        var values = job.Arguments.Select(argument => argument.Value).ToList();
        return long.Parse(values[values.IndexOf("-maxrate") + 1], System.Globalization.CultureInfo.InvariantCulture);
    }
}
