using BangerClips.Core.Jobs;

namespace BangerClips.Core.Tests.Support;

/// <summary>Answers each job with the next scripted step and records what the pipeline asked for.</summary>
internal sealed class ScriptedRunner : IFfmpegJobRunner
{
    private readonly Queue<Func<FfmpegJob, string, CancellationToken, JobResult>> steps = new();
    private int nextOutput;

    public List<(FfmpegJob Job, string InputId)> Calls { get; } = [];

    public List<string> Released { get; } = [];

    public ScriptedRunner Then(Func<FfmpegJob, string, CancellationToken, JobResult> step)
    {
        steps.Enqueue(step);
        return this;
    }

    public ScriptedRunner ThenText(string name, string text) =>
        Then((_, _, _) => new JobResult(0, new Dictionary<string, string> { [name] = text }, [], string.Empty));

    public ScriptedRunner ThenFile(long bytes) => Then((job, _, _) =>
        new JobResult(0, new Dictionary<string, string>(), [new JobOutputFile(job.FileOutputs.Single(), $"output-{++nextOutput}", bytes)], string.Empty));

    public ScriptedRunner ThenExit(int exitCode, string log = "ffmpeg log") =>
        Then((_, _, _) => new JobResult(exitCode, new Dictionary<string, string>(), [], log));

    public ValueTask<JobResult> RunAsync(
        FfmpegJob job,
        string inputFileId,
        IProgress<TimeSpan>? progress,
        CancellationToken cancellationToken)
    {
        Calls.Add((job, inputFileId));
        if (!steps.TryDequeue(out var step))
        {
            throw new InvalidOperationException($"No step scripted for job {Calls.Count}.");
        }

        progress?.Report(TimeSpan.FromSeconds(1));
        return ValueTask.FromResult(step(job, inputFileId, cancellationToken));
    }

    public ValueTask ReleaseOutputAsync(string outputId)
    {
        Released.Add(outputId);
        return ValueTask.CompletedTask;
    }
}
