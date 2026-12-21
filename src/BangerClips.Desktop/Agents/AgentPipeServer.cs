using System.IO.Pipes;
using BangerClips.Core.Agents;

namespace BangerClips.Desktop.Agents;

/// <summary>
/// Takes tool calls from the MCP companion over a named pipe only the current user can open, one call per
/// connection, and answers each with what <paramref name="handle"/> returns.
/// </summary>
internal sealed class AgentPipeServer(string pipeName, Func<AgentPipeRequest, CancellationToken, Task<AgentToolResult>> handle)
{
    // A companion sends its request as soon as it connects; one that doesn't is not waited on.
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);

    /// <returns>
    /// <see langword="false"/> when the pipe name is already taken, such as by another BangerClips window; otherwise it
    /// runs until cancelled.
    /// </returns>
    public async Task<bool> RunAsync(CancellationToken cancellationToken)
    {
        var first = true;
        while (!cancellationToken.IsCancellationRequested)
        {
            // A new listener starts as soon as the last one has a client, so calls can overlap.
            var connected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var listening = ListenAsync(first, connected, cancellationToken);
            first = false;
            if (await Task.WhenAny(connected.Task, listening) == listening && await listening == ListenEnd.NameTaken)
            {
                return false;
            }
        }

        return true;
    }

    private async Task<ListenEnd> ListenAsync(bool first, TaskCompletionSource connected, CancellationToken cancellationToken)
    {
        await using var connection = TryCreate(first);
        if (connection is null)
        {
            return ListenEnd.NameTaken;
        }

        try
        {
            await connection.WaitForConnectionAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException)
        {
            return ListenEnd.Stopped;
        }

        connected.SetResult();
        await ServeAsync(connection, cancellationToken);
        return ListenEnd.Served;
    }

    private NamedPipeServerStream? TryCreate(bool first)
    {
        try
        {
            // FirstPipeInstance keeps another process from having created the pipe to receive the calls.
            return new NamedPipeServerStream(
                pipeName,
                PipeDirection.InOut,
                NamedPipeServerStream.MaxAllowedServerInstances,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly | (first ? PipeOptions.FirstPipeInstance : PipeOptions.None));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private async Task ServeAsync(NamedPipeServerStream connection, CancellationToken cancellationToken)
    {
        try
        {
            AgentPipeRequest? request;
            using (var reading = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                reading.CancelAfter(RequestTimeout);
                request = await AgentPipe.ReadAsync(connection, AgentJsonContext.Default.AgentPipeRequest, reading.Token);
            }

            if (request is null)
            {
                return;
            }

            var result = await handle(request, cancellationToken);
            await AgentPipe.WriteAsync(connection, result, AgentJsonContext.Default.AgentToolResult, cancellationToken);
        }
        catch (InvalidDataException exception)
        {
            await TryWriteAsync(connection, AgentToolResult.Failure(exception.Message), cancellationToken);
        }
        // The companion went away or the app is closing; there is no one left to answer.
        catch (Exception exception) when (exception is IOException or OperationCanceledException or ObjectDisposedException)
        {
        }
    }

    private static async Task TryWriteAsync(Stream connection, AgentToolResult result, CancellationToken cancellationToken)
    {
        try
        {
            await AgentPipe.WriteAsync(connection, result, AgentJsonContext.Default.AgentToolResult, cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException or ObjectDisposedException)
        {
        }
    }
}
