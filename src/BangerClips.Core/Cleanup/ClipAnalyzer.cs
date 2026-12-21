using BangerClips.Core.Exports;
using BangerClips.Core.Jobs;
using BangerClips.Core.Media;

namespace BangerClips.Core.Cleanup;

/// <summary>Probes a clip, looks for inactive footage at its start and end, and plans a lossless cut around it.</summary>
public sealed class ClipAnalyzer(IFfmpegJobRunner runner, int? threads = null)
{
    /// <exception cref="InvalidDataException">The file is not a readable video, or detection failed.</exception>
    public async ValueTask<ClipAnalysis> AnalyzeAsync(string fileId, string name, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileId);
        ArgumentException.ThrowIfNullOrEmpty(name);

        var probeResult = await runner.RunAsync(FfmpegJobs.Probe(), fileId, null, cancellationToken);
        if (!probeResult.Succeeded || !probeResult.TextOutputs.TryGetValue(FfmpegJobs.ProbeOutput, out var json))
        {
            throw new InvalidDataException($"It could not be read as a video (FFprobe exit code {probeResult.ExitCode}).");
        }

        MediaProbe probe;
        try
        {
            probe = MediaProbe.Parse(json);
        }
        // ffmpeg.wasm's FFprobe reports no exit code, so an unreadable file can get this far with an empty probe.
        catch (InvalidDataException exception)
        {
            throw new InvalidDataException($"It could not be read as a video. {exception.Message}", exception);
        }

        if (!probe.HasVideo)
        {
            throw new InvalidDataException("It has no video stream.");
        }

        if (probe.DurationMilliseconds <= 0)
        {
            return new ClipAnalysis(probe, null, "It is too short to trim.");
        }

        var scan = ActivityScan.Empty;
        foreach (var window in TrimAdvisor.Windows(probe.DurationMilliseconds))
        {
            var result = await runner.RunAsync(
                FfmpegJobs.DetectInactivity(window, probe.HasVideo, probe.HasAudio, threads),
                fileId,
                null,
                cancellationToken);
            if (!result.Succeeded)
            {
                throw new InvalidDataException($"Its footage could not be analyzed (FFmpeg exit code {result.ExitCode}).");
            }

            scan = scan.Combine(ActivityLog.Parse(result.Log, window));
        }

        if (TrimAdvisor.Suggest(probe, scan) is not { } advice)
        {
            return new ClipAnalysis(probe, null, "No inactive footage found at the start or end.");
        }

        var plan = await new ExportPipeline(runner, threads).PlanAsync(
            new ExportRequest(fileId, name, probe, advice.Range, CutMode.StreamCopy, null),
            cancellationToken);
        var savings = probe.SizeBytes is { } size && plan.EstimatedBytes is { } estimate ? size - estimate : (long?)null;
        if (savings <= 0 || plan.EffectiveRange == new TrimRange(0, probe.DurationMilliseconds))
        {
            return new ClipAnalysis(probe, null, "The inactive footage is too short to save space with a lossless cut.");
        }

        return new ClipAnalysis(probe, new TrimSuggestion(advice.Range, plan.EffectiveRange, advice.Reason, savings), advice.Reason);
    }
}
