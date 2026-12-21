using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace BangerClips.Web.Tests.Support;

/// <summary>The published editor in a fresh browser, with the steps a user takes to trim a clip.</summary>
public sealed class EditorSession : IAsyncDisposable
{
    public static readonly string SampleFixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample.mp4");
    public static readonly string LongFixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "long.mp4");
    public static readonly string ClipsFixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Clips");

    // The browser's own folder picker can't be driven from a test, so it hands out a folder in the page's private
    // file system instead, which works through the same handle API.
    private const string PrivateFolderPicker = """
        globalThis.showDirectoryPicker = async () => {
            const root = await navigator.storage.getDirectory();
            return root.getDirectoryHandle("export", { create: true });
        };
        """;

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

    public ILocator CleanupStatus => Page.GetByTestId("cleanup-status");

    public Task<bool> HasWebMcpAsync() => Page.EvaluateAsync<bool>("() => typeof document.modelContext?.getTools === 'function'");

    /// <returns>The names of the tools the page registered with WebMCP, in order.</returns>
    public async Task<IReadOnlyList<string>> ListWebMcpToolsAsync() =>
        await Page.EvaluateAsync<string[]>("async () => (await document.modelContext.getTools()).map(tool => tool.name)");

    /// <summary>Calls a tool through the browser's WebMCP registry, as an agent in the browser does.</summary>
    /// <returns>Whether the call succeeded, and its result or error message.</returns>
    public async Task<(bool Succeeded, string Text)> CallWebMcpToolAsync(string name, object arguments)
    {
        var outcome = await Page.EvaluateAsync<System.Text.Json.JsonElement>("""
            async ([name, input]) => {
                const tool = (await document.modelContext.getTools()).find(candidate => candidate.name === name);
                if (tool === undefined) {
                    return { succeeded: false, text: `No tool named ${name}.` };
                }
                try {
                    const result = await document.modelContext.executeTool(tool, input);
                    const text = typeof result === "string" ? result : JSON.stringify(result);
                    const parsed = JSON.parse(text);
                    return typeof parsed?.error === "string" ? { succeeded: false, text: parsed.error } : { succeeded: true, text };
                } catch (error) {
                    return { succeeded: false, text: error instanceof Error ? error.message : String(error) };
                }
            }
            """, new object[] { name, arguments });
        return (outcome.GetProperty("succeeded").GetBoolean(), outcome.GetProperty("text").GetString() ?? string.Empty);
    }

    public ILocator ClipRow(string relativePath) => Page.Locator($"[data-testid=clip-row][data-path=\"{relativePath}\"]");

    /// <summary>Writes a file to the private folder the folder picker hands out.</summary>
    public Task WritePrivateFileAsync(string relativePath, string text) =>
        Page.EvaluateAsync("""
            async ([path, text]) => {
                let folder = await (await navigator.storage.getDirectory()).getDirectoryHandle("export", { create: true });
                const parts = path.split("/");
                for (const part of parts.slice(0, -1)) {
                    folder = await folder.getDirectoryHandle(part, { create: true });
                }
                const writable = await (await folder.getFileHandle(parts.at(-1), { create: true })).createWritable();
                await writable.write(text);
                await writable.close();
            }
            """, new[] { relativePath, text });

    /// <returns>The paths of every file in the private folder.</returns>
    public async Task<IReadOnlyList<string>> ListPrivateFilesAsync() =>
        await Page.EvaluateAsync<string[]>("""
            async () => {
                const paths = [];
                const walk = async (folder, prefix) => {
                    for await (const entry of folder.values()) {
                        if (entry.kind === "directory") {
                            await walk(entry, `${prefix}${entry.name}/`);
                        } else {
                            paths.push(`${prefix}${entry.name}`);
                        }
                    }
                };
                await walk(await (await navigator.storage.getDirectory()).getDirectoryHandle("export", { create: true }), "");
                return paths.sort();
            }
            """);

    /// <returns>Where the file from the private folder was copied to on disk.</returns>
    public async Task<string> CopyPrivateFileAsync(string relativePath)
    {
        var base64 = await Page.EvaluateAsync<string>("""
            async path => {
                let folder = await (await navigator.storage.getDirectory()).getDirectoryHandle("export");
                const parts = path.split("/");
                for (const part of parts.slice(0, -1)) {
                    folder = await folder.getDirectoryHandle(part);
                }
                const bytes = new Uint8Array(await (await (await folder.getFileHandle(parts.at(-1))).getFile()).arrayBuffer());
                let binary = "";
                for (let index = 0; index < bytes.length; index += 0x8000) {
                    binary += String.fromCharCode(...bytes.subarray(index, index + 0x8000));
                }
                return btoa(binary);
            }
            """, relativePath);
        var path = Path.Combine(downloads.FullName, relativePath.Replace('/', '-'));
        await File.WriteAllBytesAsync(path, Convert.FromBase64String(base64));
        return path;
    }

    /// <param name="crossOriginIsolated">Whether the site sends the headers that select the multithreaded core.</param>
    /// <param name="privateFolders">Whether folder pickers return the <c>export</c> folder of the page's private file system.</param>
    public static async Task<EditorSession> StartAsync(
        bool crossOriginIsolated,
        CancellationToken cancellationToken,
        bool privateFolders = false,
        bool webMcp = false)
    {
        var site = await PublishedSite.StartAsync("/BangerClips/", crossOriginIsolated, cancellationToken);
        var playwright = await Playwright.CreateAsync();
        var browser = await TestBrowser.LaunchAsync(playwright, webMcp ? [TestBrowser.WebMcpFeature] : []);
        var context = await browser.NewContextAsync(new() { AcceptDownloads = true });
        if (privateFolders)
        {
            await context.AddInitScriptAsync(PrivateFolderPicker);
        }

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

    public async Task OpenSettingsAsync()
    {
        var settings = Page.GetByRole(AriaRole.Dialog, new() { Name = "Settings" });
        if (!await settings.IsVisibleAsync())
        {
            await Page.GetByRole(AriaRole.Button, new() { Name = "Settings" }).ClickAsync();
            await Assertions.Expect(settings).ToBeVisibleAsync();
        }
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
