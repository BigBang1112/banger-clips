using BangerClips.Core.Jobs;

namespace BangerClips.Core.Tests.Support;

/// <summary>Holds its first job until released, and finishes every later job at once.</summary>
internal sealed class HeldRunner : IFfmpegJobRunner, IDisposable
{
    private static readonly JobResult Done = new(0, new Dictionary<string, string>(), [], string.Empty);

    private readonly SemaphoreSlim held = new(0, 1);

    public List<string> Started { get; } = [];

    public void ReleaseFirst() => held.Release();

    public async ValueTask<JobResult> RunAsync(
        FfmpegJob job,
        string inputFileId,
        IProgress<TimeSpan>? progress,
        CancellationToken cancellationToken)
    {
        Started.Add(inputFileId);
        if (Started.Count == 1)
        {
            await held.WaitAsync(cancellationToken);
        }

        return Done;
    }

    public ValueTask ReleaseOutputAsync(string outputId) => ValueTask.CompletedTask;

    public void Dispose() => held.Dispose();
}
