namespace BangerClips.Core.Jobs;

public interface IFfmpegJobRunner
{
    /// <param name="inputFileId">An opened file, or a <see cref="JobOutputFile.Id"/> to read back an earlier output.</param>
    /// <param name="progress">Receives how far into the output the job has written.</param>
    /// <exception cref="OperationCanceledException">The job was cancelled; the runner is ready for the next one.</exception>
    ValueTask<JobResult> RunAsync(
        FfmpegJob job,
        string inputFileId,
        IProgress<TimeSpan>? progress,
        CancellationToken cancellationToken);

    /// <summary>Discards an output that won't be saved, such as an attempt that came out over the size limit.</summary>
    ValueTask ReleaseOutputAsync(string outputId);
}
