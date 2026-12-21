using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;
using BangerClips.Web.Tests.Support;
using Microsoft.Playwright;

namespace BangerClips.Web.Tests.Integration;

[IntegrationTest]
public sealed class TrimVideoTests
{
    private static readonly string Fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample.mp4");

    [Test]
    [Arguments(false, "single-threaded")]
    [Arguments(true, "multithreaded")]
    public async Task StreamCopyExportDownloadsShorterMp4(
        bool crossOriginIsolated,
        string engine,
        CancellationToken cancellationToken)
    {
        await using var site = await PublishedSite.StartAsync("/BangerClips/", crossOriginIsolated, cancellationToken);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await TestBrowser.LaunchAsync(playwright);
        await using var context = await browser.NewContextAsync(new() { AcceptDownloads = true });
        var page = await context.NewPageAsync();
        var pageErrors = new ConcurrentQueue<string>();
        page.PageError += (_, error) => pageErrors.Enqueue(error);
        page.Console += (_, message) =>
        {
            if (message.Type == "error")
            {
                pageErrors.Enqueue(message.Text);
            }
        };

        await page.GotoAsync(site.Url.AbsoluteUri);
        await Assertions.Expect(page.GetByTestId("runtime"))
            .ToContainTextAsync(engine, new() { Timeout = TestBrowser.StartupTimeoutMilliseconds });

        await page.GetByTestId("video-input").SetInputFilesAsync(Fixture);
        await Assertions.Expect(page.GetByTestId("duration"))
            .ToHaveTextAsync("0:04.022", new() { Timeout = TestBrowser.FfmpegTimeoutMilliseconds });
        await Assertions.Expect(page.GetByLabel("Video details")).ToContainTextAsync("h264 320×180, aac");

        await page.GetByLabel("Start").FillAsync("1");
        await page.GetByLabel("End").FillAsync("3");
        await page.GetByRole(AriaRole.Button, new() { Name = "Export, keep original quality" }).ClickAsync();
        await Assertions.Expect(page.GetByTestId("status"))
            .ToContainTextAsync("Exported", new() { Timeout = TestBrowser.FfmpegTimeoutMilliseconds });

        var download = await page.RunAndWaitForDownloadAsync(() =>
            page.GetByRole(AriaRole.Button, new() { Name = "Save sample (trimmed).mp4" }).ClickAsync());
        var downloadDirectory = Directory.CreateTempSubdirectory("bangerclips-");
        try
        {
            var exportedPath = Path.Combine(downloadDirectory.FullName, download.SuggestedFilename);
            await download.SaveAsAsync(exportedPath);
            var exported = await File.ReadAllBytesAsync(exportedPath, cancellationToken);

            await Assert.That(download.SuggestedFilename).IsEqualTo("sample (trimmed).mp4");
            await Assert.That(exported.Length).IsLessThan((int)new FileInfo(Fixture).Length);
            await Assert.That(Encoding.ASCII.GetString(exported, 4, 4)).IsEqualTo("ftyp");

            // The fixture has a keyframe every second, so the copy starts exactly at 1 s. Stream copy keeps whole
            // packets, so it may run a little past 3 s, but never ends before it.
            await page.GetByTestId("video-input").SetInputFilesAsync(exportedPath);
            await Assertions.Expect(page.GetByTestId("duration"))
                .ToHaveTextAsync(new Regex(@"^0:02\.[0-4]\d\d$"), new() { Timeout = TestBrowser.FfmpegTimeoutMilliseconds });
            await Assertions.Expect(page.GetByLabel("Video details")).ToContainTextAsync("h264 320×180, aac");
        }
        finally
        {
            downloadDirectory.Delete(recursive: true);
        }

        await Assert.That(pageErrors).IsEmpty();
    }
}
