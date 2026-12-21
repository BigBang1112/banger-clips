namespace BangerClips.Core.Jobs;

public interface IFfmpegJobRunner
{
    /// <param name="progress">Receives how far into the output the job has written.</param>
    /// <exception cref="OperationCanceledException">The job was cancelled; the runner is ready for the next one.</exception>
    ValueTask<JobResult> RunAsync(
        FfmpegJob job,
        string inputFileId,
        IProgress<TimeSpan>? progress,
        CancellationToken cancellationToken);
}
