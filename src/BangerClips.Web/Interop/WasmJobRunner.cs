using System.Text.Json;
using BangerClips.Core.Jobs;
using Microsoft.JSInterop;

namespace BangerClips.Web.Interop;

public sealed class WasmJobRunner(EditorModule editor) : IFfmpegJobRunner
{
    public async ValueTask<JobResult> RunAsync(
        FfmpegJob job,
        string inputFileId,
        IProgress<TimeSpan>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentException.ThrowIfNullOrEmpty(inputFileId);
        cancellationToken.ThrowIfCancellationRequested();

        using var sink = DotNetObjectReference.Create(new JobProgressSink(progress));
        var running = editor.RunJobAsync(job, inputFileId, sink).AsTask();

        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using (cancellationToken.Register(() => cancelled.TrySetResult()))
        {
            if (await Task.WhenAny(running, cancelled.Task) == cancelled.Task)
            {
                // The browser ends the job by ending its worker, and the job then reports that it was cancelled.
                await editor.CancelJobAsync();
            }
        }

        var outcome = await running;
        if (outcome.Cancelled)
        {
            throw new OperationCanceledException(cancellationToken);
        }

        return outcome.Result?.Deserialize(JobsJsonContext.Default.JobResult) ??
            throw new EditorInteropException("The FFmpeg runner returned no result.");
    }

    public ValueTask ReleaseOutputAsync(string outputId) => editor.ReleaseOutputAsync(outputId);
}
