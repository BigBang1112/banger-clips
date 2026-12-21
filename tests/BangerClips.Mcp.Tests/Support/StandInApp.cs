using System.Collections.Concurrent;
using System.IO.Pipes;
using BangerClips.Core.Agents;

namespace BangerClips.Mcp.Tests.Support;

/// <summary>Answers agent pipe calls the way the desktop app does, on a pipe of its own, and keeps every request.</summary>
internal sealed class StandInApp : IAsyncDisposable
{
    private readonly CancellationTokenSource stop = new();
    private readonly SemaphoreSlim stopped = new(0, 1);

    public StandInApp(Func<AgentPipeRequest, AgentToolResult> answer)
    {
        _ = ServeAsync(answer, stop.Token);
    }

    public string PipeName { get; } = $"BangerClips.Tests.{Guid.NewGuid():N}";

    public ConcurrentQueue<AgentPipeRequest> Requests { get; } = new();

    private async Task ServeAsync(Func<AgentPipeRequest, AgentToolResult> answer, CancellationToken cancellationToken)
    {
        try
        {
            await ServeEachAsync(answer, cancellationToken);
        }
        finally
        {
            stopped.Release();
        }
    }

    private async Task ServeEachAsync(Func<AgentPipeRequest, AgentToolResult> answer, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            await using var pipe = new NamedPipeServerStream(
                PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            try
            {
                await pipe.WaitForConnectionAsync(cancellationToken);
                if (await AgentPipe.ReadAsync(pipe, AgentJsonContext.Default.AgentPipeRequest, cancellationToken) is { } request)
                {
                    Requests.Enqueue(request);
                    await AgentPipe.WriteAsync(pipe, answer(request), AgentJsonContext.Default.AgentToolResult, cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (IOException)
            {
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await stop.CancelAsync();
        await stopped.WaitAsync();
        stop.Dispose();
        stopped.Dispose();
    }
}
