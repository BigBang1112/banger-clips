using System.IO.Pipes;
using System.Text.Json;
using BangerClips.Core.Agents;

namespace BangerClips.Desktop.Tests.Support;

/// <summary>Makes one call over an agent pipe, as the MCP companion does.</summary>
internal static class PipeClient
{
    public static async Task<AgentToolResult?> CallAsync(string pipeName, string tool, string argumentsJson, CancellationToken cancellationToken)
    {
        await using var pipe = await ConnectAsync(pipeName, cancellationToken);
        using var arguments = JsonDocument.Parse(argumentsJson);
        await AgentPipe.WriteAsync(pipe, new AgentPipeRequest(tool, arguments.RootElement), AgentJsonContext.Default.AgentPipeRequest, cancellationToken);
        return await AgentPipe.ReadAsync(pipe, AgentJsonContext.Default.AgentToolResult, cancellationToken);
    }

    public static async Task<NamedPipeClientStream> ConnectAsync(string pipeName, CancellationToken cancellationToken)
    {
        var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        try
        {
            await pipe.ConnectAsync(5_000, cancellationToken);
            return pipe;
        }
        catch
        {
            await pipe.DisposeAsync();
            throw;
        }
    }
}
