using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace BangerClips.Web.Tests.Support;

/// <summary>Serves the published app from a loopback server, as a static host does.</summary>
public sealed class PublishedSite : IAsyncDisposable
{
    private readonly WebApplication server;

    private PublishedSite(WebApplication server, Uri url)
    {
        this.server = server;
        Url = url;
    }

    public Uri Url { get; }

    public static string RepositoryRoot { get; } = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);

    /// <param name="crossOriginIsolated">Sends the headers that let the app load the multithreaded FFmpeg core.</param>
    public static async Task<PublishedSite> StartAsync(
        string basePath,
        bool crossOriginIsolated,
        CancellationToken cancellationToken)
    {
        var webRoot = Path.GetFullPath(
            Environment.GetEnvironmentVariable("BANGERCLIPS_WEB_ROOT") ?? "artifacts/web/wwwroot",
            RepositoryRoot);
        if (!File.Exists(Path.Combine(webRoot, "index.html")))
        {
            throw new DirectoryNotFoundException(
                $"Publish BangerClips.Web to '{webRoot}' before running the browser tests, or set BANGERCLIPS_WEB_ROOT.");
        }

        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            ContentRootPath = webRoot,
            WebRootPath = webRoot
        });
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));

        // Serve every published file, as a static host does; the default provider skips unknown types such as .dat.
        var fileServerOptions = new FileServerOptions();
        fileServerOptions.StaticFileOptions.ServeUnknownFileTypes = true;
        fileServerOptions.StaticFileOptions.DefaultContentType = "application/octet-stream";

        var server = builder.Build();
        try
        {
            if (crossOriginIsolated)
            {
                server.Use((context, next) =>
                {
                    context.Response.Headers["Cross-Origin-Opener-Policy"] = "same-origin";
                    context.Response.Headers["Cross-Origin-Embedder-Policy"] = "require-corp";
                    return next(context);
                });
            }

            if (basePath == "/")
            {
                server.UseFileServer(fileServerOptions);
            }
            else
            {
                server.Map(basePath.TrimEnd('/'), site => site.UseFileServer(fileServerOptions));
            }

            await server.StartAsync(cancellationToken);
            return new PublishedSite(server, new Uri(new Uri(server.Urls.Single()), basePath));
        }
        catch
        {
            await server.DisposeAsync();
            throw;
        }
    }

    public ValueTask DisposeAsync() => server.DisposeAsync();
}
