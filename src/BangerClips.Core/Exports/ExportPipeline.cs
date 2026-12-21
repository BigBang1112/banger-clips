using BangerClips.Core.Jobs;
using BangerClips.Core.Media;

namespace BangerClips.Core.Exports;

/// <summary>Plans an export for the user to approve, then renders and verifies it with either FFmpeg runner.</summary>
/// <param name="encoderThreads">Threads for decoding and encoding, or null to let FFmpeg choose.</param>
public sealed class ExportPipeline(IFfmpegJobRunner runner, int? encoderThreads = null)
{
    public const int MaximumEncodeAttempts = 3;

    // Each retry aims this far under the limit, scaled by how far over the last attempt came out.
    private const double RetryMargin = 0.95;

    private const string OutputBaseName = "export";

    /// <exception cref="InvalidDataException">The source's keyframes could not be read.</exception>
    public async ValueTask<ExportPlan> PlanAsync(ExportRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var source = request.Source;
        if (!request.Range.FitsWithin(source.DurationMilliseconds))
        {
            throw new ArgumentException("The range ends after the video does.", nameof(request));
        }

        if (request.Mode == CutMode.Precise)
        {
            return new ExportPlan(
                request,
                request.Range,
                request.MaximumBytes is null ? ExportMethod.Encode : ExportMethod.EncodeToFit,
                request.MaximumBytes,
                DroppedStreams(source, reencoded: true));
        }

        var start = await FindCopyStartAsync(request, cancellationToken);
        var effective = new TrimRange(start, request.Range.EndMilliseconds);
        var estimate = source.SizeBytes is { } size && source.DurationMilliseconds > 0
            ? (long)(size * (effective.DurationMilliseconds / (double)source.DurationMilliseconds))
            : (long?)null;
        var encodes = request.MaximumBytes is { } limit && estimate > limit;
        return new ExportPlan(
            request,
            effective,
            encodes ? ExportMethod.EncodeToFit : ExportMethod.StreamCopy,
            encodes ? request.MaximumBytes : estimate,
            DroppedStreams(source, reencoded: encodes));
    }

    /// <exception cref="OperationCanceledException">The export was cancelled; nothing it wrote is kept.</exception>
    public async ValueTask<ExportOutcome> RenderAsync(
        ExportPlan plan,
        IProgress<ExportProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var request = plan.Request;

        if (plan.Method == ExportMethod.StreamCopy)
        {
            var extension = ExportNaming.ContainerExtension(request.SourceName);
            var result = await runner.RunAsync(
                FfmpegJobs.StreamCopyTrim(request.Range, OutputBaseName + extension),
                request.InputFileId,
                Report(progress, ExportStage.Copying, 0),
                cancellationToken);
            if (!result.Succeeded || result.Files.Count != 1)
            {
                return Failed(plan, ExportMethod.StreamCopy, 0, $"FFmpeg could not copy the range (exit code {result.ExitCode}).", result.Log);
            }

            var copy = result.Files[0];
            if (request.MaximumBytes is not { } limit || copy.Bytes <= limit)
            {
                return await VerifyAsync(plan, ExportMethod.StreamCopy, copy, extension, 0, result.Log, progress, cancellationToken);
            }

            // The size estimate was too low; the approved range still fits after re-encoding.
            await runner.ReleaseOutputAsync(copy.Id);
            return await EncodeToFitAsync(plan, limit, progress, cancellationToken);
        }

        if (plan.Method == ExportMethod.Encode)
        {
            var extension = ExportNaming.EncodedContainerExtension(request.SourceName);
            var result = await runner.RunAsync(
                FfmpegJobs.Encode(plan.EffectiveRange, OutputBaseName + extension, new EncodeSettings(null, null, encoderThreads)),
                request.InputFileId,
                Report(progress, ExportStage.Encoding, 1),
                cancellationToken);
            return result.Succeeded && result.Files.Count == 1
                ? await VerifyAsync(plan, ExportMethod.Encode, result.Files[0], extension, 1, result.Log, progress, cancellationToken)
                : Failed(plan, ExportMethod.Encode, 1, $"FFmpeg could not encode the range (exit code {result.ExitCode}).", result.Log);
        }

        return await EncodeToFitAsync(
            plan,
            request.MaximumBytes ?? throw new ArgumentException("Encoding to fit needs a size limit.", nameof(plan)),
            progress,
            cancellationToken);
    }

    private async ValueTask<ExportOutcome> EncodeToFitAsync(
        ExportPlan plan,
        long limit,
        IProgress<ExportProgress>? progress,
        CancellationToken cancellationToken)
    {
        var request = plan.Request;
        var duration = plan.EffectiveRange.DurationMilliseconds;
        var audioStreams = request.Source.AudioStreams.Count();
        var extension = ExportNaming.EncodedContainerExtension(request.SourceName);
        var scale = 1d;
        long lastBytes = 0;
        var log = string.Empty;

        for (var attempt = 1; attempt <= MaximumEncodeAttempts; attempt++)
        {
            if (SizeBudget.For(limit, duration, audioStreams, scale) is not { } budget)
            {
                var smallest = SizeBudget.SmallestFittingBytes(duration, audioStreams);
                var failure = attempt == 1
                    ? $"{Timestamps.Format(duration)} of video can't fit in {ByteSizes.Format(limit)}. Allow at least {ByteSizes.Format(smallest)}, or keep a shorter range."
                    : $"The export still came out at {ByteSizes.Format(lastBytes)}, over the {ByteSizes.Format(limit)} limit, and can't be made smaller. Allow more, or keep a shorter range.";
                return Failed(plan, ExportMethod.EncodeToFit, attempt - 1, failure, log);
            }

            var settings = new EncodeSettings(budget.VideoBitrate, audioStreams > 0 ? budget.AudioBitrate : null, encoderThreads);
            var result = await runner.RunAsync(
                FfmpegJobs.Encode(plan.EffectiveRange, OutputBaseName + extension, settings),
                request.InputFileId,
                Report(progress, ExportStage.Encoding, attempt),
                cancellationToken);
            log = result.Log;
            if (!result.Succeeded || result.Files.Count != 1)
            {
                return Failed(plan, ExportMethod.EncodeToFit, attempt, $"FFmpeg could not encode the range (exit code {result.ExitCode}).", log);
            }

            var file = result.Files[0];
            if (file.Bytes <= limit)
            {
                return await VerifyAsync(plan, ExportMethod.EncodeToFit, file, extension, attempt, log, progress, cancellationToken);
            }

            lastBytes = file.Bytes;
            await runner.ReleaseOutputAsync(file.Id);
            scale *= limit / (double)file.Bytes * RetryMargin;
        }

        return Failed(
            plan,
            ExportMethod.EncodeToFit,
            MaximumEncodeAttempts,
            $"After {MaximumEncodeAttempts} attempts the export was still {ByteSizes.Format(lastBytes)}, over the {ByteSizes.Format(limit)} limit. Allow more, or keep a shorter range.",
            log);
    }

    private async ValueTask<ExportOutcome> VerifyAsync(
        ExportPlan plan,
        ExportMethod method,
        JobOutputFile file,
        string extension,
        int attempts,
        string log,
        IProgress<ExportProgress>? progress,
        CancellationToken cancellationToken)
    {
        progress?.Report(new ExportProgress(ExportStage.Verifying, attempts, TimeSpan.Zero));
        IReadOnlyList<string> problems;
        var keep = false;
        try
        {
            var result = await runner.RunAsync(FfmpegJobs.Probe(), file.Id, null, cancellationToken);
            problems = result.Succeeded && result.TextOutputs.TryGetValue(FfmpegJobs.ProbeOutput, out var json)
                ? CheckProbe(plan, method, json, file.Bytes)
                : [$"The export could not be read back (FFprobe exit code {result.ExitCode})."];
            keep = problems.Count == 0;
        }
        finally
        {
            if (!keep)
            {
                await runner.ReleaseOutputAsync(file.Id);
            }
        }

        var fileName = ExportNaming.TrimmedFileName(plan.Request.SourceName, extension);
        return keep
            ? new ExportOutcome(file, fileName, method, attempts, null, log)
            : Failed(plan, method, attempts, "The export did not pass its checks: " + string.Join(' ', problems), log);
    }

    private static IReadOnlyList<string> CheckProbe(ExportPlan plan, ExportMethod method, string json, long bytes)
    {
        try
        {
            return ExportVerifier.Check(plan, method, MediaProbe.Parse(json), bytes);
        }
        catch (InvalidDataException exception)
        {
            return [$"The export could not be read back: {exception.Message}"];
        }
    }

    private async ValueTask<long> FindCopyStartAsync(ExportRequest request, CancellationToken cancellationToken)
    {
        var start = request.Range.StartMilliseconds;
        if (start == 0 || request.Source.MainVideo is not { } video)
        {
            return start;
        }

        var absoluteStart = request.Source.StartSeconds + (start / 1000m);
        foreach (var fromBeginning in (bool[])[false, true])
        {
            if (fromBeginning && start <= FfmpegJobs.KeyframeSearchMilliseconds)
            {
                break;
            }

            var job = FfmpegJobs.Keyframes(request.Source.StartSeconds, video.Index, start, fromBeginning);
            var result = await runner.RunAsync(job, request.InputFileId, null, cancellationToken);
            if (!result.Succeeded || !result.TextOutputs.TryGetValue(FfmpegJobs.KeyframesOutput, out var json))
            {
                throw new InvalidDataException($"The video's keyframes could not be read (FFprobe exit code {result.ExitCode}).");
            }

            if (KeyframeProbe.LastAtOrBefore(json, absoluteStart) is { } keyframe)
            {
                var relative = (long)decimal.Floor((keyframe - request.Source.StartSeconds) * 1000);
                return Math.Clamp(relative, 0, start);
            }
        }

        // Without an earlier keyframe, the copy starts at the beginning of the video.
        return 0;
    }

    private static IReadOnlyList<MediaStreamInfo> DroppedStreams(MediaProbe source, bool reencoded) =>
        [.. source.Streams.Where(stream => !(stream.IsAudio || stream.IsVideo || (!reencoded && stream.CodecType == "video")))];

    private static StageProgress? Report(IProgress<ExportProgress>? progress, ExportStage stage, int attempt) =>
        progress is null ? null : new StageProgress(progress, stage, attempt);

    private static ExportOutcome Failed(ExportPlan plan, ExportMethod method, int attempts, string failure, string log) =>
        new(null, ExportNaming.TrimmedFileName(plan.Request.SourceName), method, attempts, failure, log);
}
