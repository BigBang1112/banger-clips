using ModelContextProtocol.Client;

namespace BangerClips.Mcp.Tests.Support;

/// <summary>Starts the companion from the build output and connects to it over stdio, as an agent client does.</summary>
internal static class Companion
{
    private static readonly string Assembly = Path.Combine(AppContext.BaseDirectory, "BangerClips.Mcp.dll");

    public static Task<McpClient> ConnectAsync(string pipeName, CancellationToken cancellationToken) =>
        McpClient.CreateAsync(
            new StdioClientTransport(new StdioClientTransportOptions
            {
                Name = "bangerclips",
                Command = "dotnet",
                Arguments = [Assembly],
                EnvironmentVariables = new Dictionary<string, string?> { [Core.Agents.AgentPipe.NameVariable] = pipeName },
            }),
            cancellationToken: cancellationToken);
}
