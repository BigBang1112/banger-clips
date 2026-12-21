namespace BangerClips.Core.Jobs;

/// <summary>
/// Runs one job at a time. Folder analysis keeps FFmpeg busy in the background, and a job started meanwhile, such as
/// a keyframe lookup, waits its turn instead of failing.
/// </summary>
public sealed class SerialJobRunner(IFfmpegJobRunner inner) : IFfmpegJobRunner, IDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);

    public async ValueTask<JobResult> RunAsync(
        FfmpegJob job,
        string inputFileId,
        IProgress<TimeSpan>? progress,
        CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            return await inner.RunAsync(job, inputFileId, progress, cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    public ValueTask ReleaseOutputAsync(string outputId) => inner.ReleaseOutputAsync(outputId);

    public void Dispose() => gate.Dispose();
}
