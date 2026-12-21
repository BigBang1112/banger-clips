using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services
    .AddMcpServer(options => options.ServerInfo = new Implementation
    {
        Name = "bangerclips",
        Version = typeof(Program).Assembly.GetName().Version!.ToString()
    })
    .WithStdioServerTransport();

await builder.Build().RunAsync();
