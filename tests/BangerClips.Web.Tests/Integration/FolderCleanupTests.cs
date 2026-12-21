using System.Text.RegularExpressions;
using BangerClips.Web.Tests.Support;
using Microsoft.Playwright;
using TUnit.Assertions.Enums;

namespace BangerClips.Web.Tests.Integration;

/// <summary>Cleans up the nested Clips fixture once per ffmpeg.wasm core, saving into the page's private file system.</summary>
[IntegrationTest]
public sealed class FolderCleanupTests
{
    private const string Intro = "Clips/intro.mp4";
    private const string Outro = "Clips/Session 2/outro.mp4";
    private const string Broken = "Clips/Session 2/broken.mp4";
    private const string Steady = "Clips/steady.mp4";

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ApprovedCutsKeepTheFolderLayoutAndNeverReplaceFiles(bool crossOriginIsolated, CancellationToken cancellationToken)
    {
        await using var editor = await EditorSession.StartAsync(crossOriginIsolated, cancellationToken, privateFolders: true);
        var page = editor.Page;
        await page.GetByRole(AriaRole.Button, new() { Name = "Clean up folder" }).ClickAsync();

        await page.GetByTestId("folder-input").SetInputFilesAsync(EditorSession.ClipsFixture);
        await Assertions.Expect(page.GetByTestId("clip-row")).ToHaveCountAsync(4);
        await Assertions.Expect(editor.CleanupStatus)
            .ToContainTextAsync("Analysis finished", new() { Timeout = TestBrowser.FfmpegTimeoutMilliseconds });

        await ExpectRowAsync(editor, Intro, "Inactive for the first 2.5 s (black, frozen, silent).", "Suggested");
        await ExpectRowAsync(editor, Outro, "Inactive for the last 3.0 s (frozen, silent).", "Suggested");
        await ExpectRowAsync(editor, Steady, "No inactive footage found at the start or end.", "No change");
        await ExpectRowAsync(editor, Broken, "Not analyzed: It could not be read as a video", "Failed");
        await Assertions.Expect(editor.ClipRow(Intro).GetByTestId("savings")).ToContainTextAsync("about");

        var review = page.GetByTestId("clip-review");
        await editor.ClipRow(Outro).GetByRole(AriaRole.Button).ClickAsync();
        await Assertions.Expect(review.GetByLabel("Keep until")).ToHaveValueAsync("0:03.500");
        await review.GetByLabel("Keep until").FillAsync("4");
        await review.GetByLabel("Keep until").PressAsync("Tab");
        await Assertions.Expect(review).ToContainTextAsync("Keeping 0:04.000");
        await review.GetByRole(AriaRole.Button, new() { Name = "Approve" }).ClickAsync();
        await Assertions.Expect(editor.ClipRow(Outro).GetByTestId("clip-status"))
            .ToHaveTextAsync("Approved", new() { Timeout = TestBrowser.FfmpegTimeoutMilliseconds });

        await editor.ClipRow(Intro).GetByRole(AriaRole.Button).ClickAsync();
        await Assertions.Expect(review.GetByLabel("Keep from")).ToHaveValueAsync("0:02.000");
        await review.GetByRole(AriaRole.Button, new() { Name = "Approve" }).ClickAsync();
        await Assertions.Expect(editor.ClipRow(Intro).GetByTestId("clip-status"))
            .ToHaveTextAsync("Approved", new() { Timeout = TestBrowser.FfmpegTimeoutMilliseconds });

        await editor.ClipRow(Steady).GetByRole(AriaRole.Button).ClickAsync();
        await review.GetByRole(AriaRole.Button, new() { Name = "Approve" }).ClickAsync();
        await Assertions.Expect(editor.CleanupStatus).ToContainTextAsync("That keeps the whole clip");
        await review.GetByRole(AriaRole.Button, new() { Name = "Skip" }).ClickAsync();
        await Assertions.Expect(editor.ClipRow(Steady).GetByTestId("clip-status")).ToHaveTextAsync("Skipped");

        await editor.WritePrivateFileAsync("Clips/intro (trimmed).mp4", "already here");
        await page.GetByRole(AriaRole.Button, new() { Name = "Export approved (2)" }).ClickAsync();
        var report = page.GetByTestId("cleanup-report");
        await Assertions.Expect(report).ToContainTextAsync("Exported 1 clip:", new() { Timeout = TestBrowser.FfmpegTimeoutMilliseconds });
        await Assertions.Expect(report).ToContainTextAsync(new Regex(@"of originals became [\d.]+ KiB, saving [\d.]+ KiB\. 1 clip failed\."));
        await Assertions.Expect(editor.CleanupStatus).ToContainTextAsync("Saved the exports in export");
        await ExpectRowAsync(editor, Intro, "Clips/intro (trimmed).mp4 already exists in the destination", "Export failed");
        await Assertions.Expect(editor.ClipRow(Outro).GetByTestId("clip-status")).ToHaveTextAsync("Saved as Clips/Session 2/outro (trimmed).mp4");
        await Assertions.Expect(editor.ClipRow(Outro).GetByTestId("savings")).ToContainTextAsync("KiB → ");

        await Assert.That(await editor.ListPrivateFilesAsync())
            .IsEquivalentTo(["Clips/Session 2/outro (trimmed).mp4", "Clips/intro (trimmed).mp4"], CollectionOrdering.Matching);
        var collision = await editor.CopyPrivateFileAsync("Clips/intro (trimmed).mp4");
        await Assert.That(await File.ReadAllTextAsync(collision, cancellationToken)).IsEqualTo("already here");

        var exported = await editor.CopyPrivateFileAsync("Clips/Session 2/outro (trimmed).mp4");
        await Assert.That(new FileInfo(exported).Length).IsLessThan(new FileInfo(Path.Combine(EditorSession.ClipsFixture, "Session 2", "outro.mp4")).Length);
        await page.GetByRole(AriaRole.Button, new() { Name = "Trim video" }).ClickAsync();
        // A copy keeps whole packets, so it may run a little past 4 s, as the export check allows, but never ends before it.
        await editor.OpenAsync(exported, new Regex(@"^0:04\.[0-3]\d\d$"));
        await Assertions.Expect(page.GetByLabel("Video details")).ToContainTextAsync("h264 160×90, aac");
        await Assert.That(editor.PageErrors).IsEmpty();
    }

    private static async Task ExpectRowAsync(EditorSession editor, string relativePath, string finding, string status)
    {
        var row = editor.ClipRow(relativePath);
        await Assertions.Expect(row.GetByTestId("finding")).ToContainTextAsync(finding);
        await Assertions.Expect(row.GetByTestId("clip-status")).ToHaveTextAsync(status);
    }
}
