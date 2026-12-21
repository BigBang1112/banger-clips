using System.Collections.Concurrent;
using System.Net;
using BangerClips.Web.Tests.Support;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

namespace BangerClips.Web.Tests.Integration;

[IntegrationTest]
public sealed class PublishedEditorTests
{
    [Test]
    [Arguments("/")]
    [Arguments("/BangerClips/")]
    public async Task PublishedShellLoads(string basePath, CancellationToken cancellationToken)
    {
        var repositoryRoot = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var webRoot = Path.GetFullPath(
            Environment.GetEnvironmentVariable("BANGERCLIPS_WEB_ROOT") ?? "artifacts/web/wwwroot",
            repositoryRoot);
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

        await using var server = builder.Build();
        if (basePath == "/")
        {
            server.UseFileServer(fileServerOptions);
        }
        else
        {
            server.Map(basePath.TrimEnd('/'), site => site.UseFileServer(fileServerOptions));
        }

        await server.StartAsync(cancellationToken);

        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Channel = BrowserChannel() });
        var page = await browser.NewPageAsync();
        var failedResponses = new ConcurrentQueue<string>();
        page.Response += (_, response) =>
        {
            if (!response.Ok)
            {
                failedResponses.Enqueue($"{response.Status} {response.Url}");
            }
        };

        var url = new Uri(new Uri(server.Urls.Single()), basePath);
        await page.GotoAsync(url.AbsoluteUri);
        // A cold Blazor WebAssembly start can outlast the default 5 s expect timeout.
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "BangerClips" }))
            .ToBeVisibleAsync(new() { Timeout = 30_000 });

        var folderButton = page.GetByRole(AriaRole.Button, new() { Name = "Clean up folder" });
        await folderButton.ClickAsync();
        await Assertions.Expect(folderButton).ToHaveAttributeAsync("aria-pressed", "true");

        var trimButton = page.GetByRole(AriaRole.Button, new() { Name = "Trim video" });
        await trimButton.ClickAsync();
        await Assertions.Expect(trimButton).ToHaveAttributeAsync("aria-pressed", "true");

        await Assert.That(failedResponses).IsEmpty();
    }

    /// <summary>
    /// Chooses the browser. CI (where <c>CI</c> is set) uses the Chromium build pinned by Playwright, which
    /// <c>playwright.ps1 install</c> downloads. Locally, the installed Edge (Chrome off Windows) is used, so no
    /// download is needed. <c>BANGERCLIPS_BROWSER_CHANNEL</c> overrides both; <c>bundled</c> selects the pinned build.
    /// </summary>
    private static string? BrowserChannel() =>
        Environment.GetEnvironmentVariable("BANGERCLIPS_BROWSER_CHANNEL") switch
        {
            "bundled" => null,
            { Length: > 0 } channel => channel,
            _ when !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI")) => null,
            _ => OperatingSystem.IsWindows() ? "msedge" : "chrome",
        };
}
