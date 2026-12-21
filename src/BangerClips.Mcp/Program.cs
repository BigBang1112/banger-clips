using BangerClips.Core.Agents;
using BangerClips.Mcp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

var editor = new EditorPipeClient(AgentPipe.Name);

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services
    .AddMcpServer(options => options.ServerInfo = new Implementation
    {
        Name = "bangerclips",
        Version = typeof(Program).Assembly.GetName().Version!.ToString()
    })
    .WithStdioServerTransport()
    .WithListToolsHandler((_, _) => ValueTask.FromResult(McpTools.List()))
    .WithCallToolHandler(async (request, cancellationToken) =>
    {
        var call = request.Params ?? throw new ArgumentException("A tool call needs a tool name.");
        return McpTools.ToResult(await editor.CallAsync(call.Name, McpTools.Arguments(call.Arguments), cancellationToken));
    });

await builder.Build().RunAsync();
