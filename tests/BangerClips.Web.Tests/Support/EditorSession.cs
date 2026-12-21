using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace BangerClips.Web.Tests.Support;

/// <summary>The published editor in a fresh browser, with the steps a user takes to trim a clip.</summary>
public sealed class EditorSession : IAsyncDisposable
{
    public static readonly string SampleFixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample.mp4");
    public static readonly string LongFixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "long.mp4");

    private readonly PublishedSite site;
    private readonly IPlaywright playwright;
    private readonly IBrowser browser;
    private readonly IBrowserContext context;
    private readonly DirectoryInfo downloads = Directory.CreateTempSubdirectory("bangerclips-");

    private EditorSession(PublishedSite site, IPlaywright playwright, IBrowser browser, IBrowserContext context, IPage page)
    {
        this.site = site;
        this.playwright = playwright;
        this.browser = browser;
        this.context = context;
        Page = page;
        page.PageError += (_, error) => PageErrors.Enqueue(error);
        page.Console += (_, message) =>
        {
            if (message.Type == "error")
            {
                PageErrors.Enqueue(message.Text);
            }
        };
    }

    public IPage Page { get; }

    public ConcurrentQueue<string> PageErrors { get; } = new();

    public ILocator Status => Page.GetByTestId("status");

    public ILocator Review => Page.GetByTestId("review");

    /// <param name="crossOriginIsolated">Whether the site sends the headers that select the multithreaded core.</param>
    public static async Task<EditorSession> StartAsync(bool crossOriginIsolated, CancellationToken cancellationToken)
    {
        var site = await PublishedSite.StartAsync("/BangerClips/", crossOriginIsolated, cancellationToken);
        var playwright = await Playwright.CreateAsync();
        var browser = await TestBrowser.LaunchAsync(playwright);
        var context = await browser.NewContextAsync(new() { AcceptDownloads = true });
        var session = new EditorSession(site, playwright, browser, context, await context.NewPageAsync());

        await session.Page.GotoAsync(site.Url.AbsoluteUri);
        await Assertions.Expect(session.Page.GetByTestId("runtime"))
            .ToContainTextAsync(crossOriginIsolated ? "multithreaded" : "single-threaded", new() { Timeout = TestBrowser.StartupTimeoutMilliseconds });
        return session;
    }

    public Task OpenAsync(string path, string expectedDuration) =>
        OpenAsync(path, new Regex($"^{Regex.Escape(expectedDuration)}$"));

    public async Task OpenAsync(string path, Regex expectedDuration)
    {
        await Page.GetByTestId("video-input").SetInputFilesAsync(path);
        await Assertions.Expect(Page.GetByTestId("duration"))
            .ToHaveTextAsync(expectedDuration, new() { Timeout = TestBrowser.FfmpegTimeoutMilliseconds });
    }

    public async Task SetRangeAsync(string start, string end)
    {
        var startField = Page.GetByLabel("Start time");
        await startField.FillAsync(start);
        await startField.PressAsync("Tab");
        var endField = Page.GetByLabel("End time");
        await endField.FillAsync(end);
        await endField.PressAsync("Tab");
    }

    // Reuniverse draws its own radio buttons and check boxes over hidden inputs, so the label is what a user clicks.
    public Task ChoosePreciseCutAsync() => ClickLabelAsync(AriaRole.Radio, "Precise cut");

    public async Task LimitSizeAsync(string amount, string unit)
    {
        await ClickLabelAsync(AriaRole.Checkbox, "Limit the file size");
        await Page.GetByLabel("Maximum size").FillAsync(amount);
        await Page.GetByLabel("Maximum size").PressAsync("Tab");
        await Page.GetByLabel("Size unit").SelectOptionAsync(unit);
    }

    public async Task ReviewAsync()
    {
        await Page.GetByRole(AriaRole.Button, new() { Name = "Review export" }).ClickAsync();
        await Assertions.Expect(Review).ToBeVisibleAsync(new() { Timeout = TestBrowser.FfmpegTimeoutMilliseconds });
    }

    public Task StartExportAsync() => Page.GetByRole(AriaRole.Button, new() { Name = "Export", Exact = true }).ClickAsync();

    public async Task ExportAsync()
    {
        await StartExportAsync();
        await Assertions.Expect(Status).ToContainTextAsync("Exported", new() { Timeout = TestBrowser.FfmpegTimeoutMilliseconds });
    }

    private async Task ClickLabelAsync(AriaRole role, string name)
    {
        await Page.Locator("label", new() { HasText = name }).ClickAsync();
        await Assertions.Expect(Page.GetByRole(role, new() { Name = name })).ToBeCheckedAsync();
    }

    /// <returns>Where the downloaded export was saved.</returns>
    public async Task<string> SaveAsync(string fileName)
    {
        var download = await Page.RunAndWaitForDownloadAsync(() =>
            Page.GetByRole(AriaRole.Button, new() { Name = $"Save {fileName}" }).ClickAsync());
        var path = Path.Combine(downloads.FullName, download.SuggestedFilename);
        await download.SaveAsAsync(path);
        return path;
    }

    public async ValueTask DisposeAsync()
    {
        await context.DisposeAsync();
        await browser.DisposeAsync();
        playwright.Dispose();
        await site.DisposeAsync();
        downloads.Delete(recursive: true);
    }
}
