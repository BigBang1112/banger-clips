using System.IO.Pipes;
using System.Text.Json;
using BangerClips.Core.Agents;

namespace BangerClips.Mcp;

/// <summary>
/// Forwards one tool call to the desktop app over its agent pipe. Each call connects anew, so the app can be closed
/// and reopened between calls, and each finds out whether it is running and allows access.
/// </summary>
internal sealed class EditorPipeClient(string pipeName, int connectTimeoutMilliseconds = 2_000)
{
    public const string NotRunning =
        "BangerClips isn't running. Ask the user to open the BangerClips desktop app and turn on agent access.";

    public async Task<AgentToolResult> CallAsync(string tool, JsonElement arguments, CancellationToken cancellationToken)
    {
        // CurrentUserOnly also checks that the pipe belongs to this user, so another account can't pose as the app.
        await using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        try
        {
            await pipe.ConnectAsync(connectTimeoutMilliseconds, cancellationToken);
        }
        catch (TimeoutException)
        {
            return AgentToolResult.Failure(NotRunning);
        }

        try
        {
            await AgentPipe.WriteAsync(pipe, new AgentPipeRequest(tool, arguments), AgentJsonContext.Default.AgentPipeRequest, cancellationToken);
            return await AgentPipe.ReadAsync(pipe, AgentJsonContext.Default.AgentToolResult, cancellationToken) ??
                AgentToolResult.Failure("BangerClips closed the connection without answering. It may have been closed.");
        }
        catch (IOException)
        {
            return AgentToolResult.Failure("The connection to BangerClips was lost. It may have been closed.");
        }
        catch (InvalidDataException exception)
        {
            return AgentToolResult.Failure($"BangerClips sent an answer that couldn't be read: {exception.Message}");
        }
    }
}
