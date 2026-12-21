using System.Text;
using System.Text.RegularExpressions;
using BangerClips.Web.Tests.Support;
using Microsoft.Playwright;

namespace BangerClips.Web.Tests.Integration;

/// <summary>Each export runs once per ffmpeg.wasm core: without cross-origin isolation (single-threaded) and with it.</summary>
[IntegrationTest]
public sealed class TrimVideoTests
{
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task StreamCopyStartsAtThePreviousKeyframe(bool crossOriginIsolated, CancellationToken cancellationToken)
    {
        await using var editor = await EditorSession.StartAsync(crossOriginIsolated, cancellationToken);
        await editor.OpenAsync(EditorSession.SampleFixture, "0:04.022");
        await Assertions.Expect(editor.Page.GetByLabel("Video details")).ToContainTextAsync("h264 320×180, aac");

        await editor.SetRangeAsync("1.5", "3");
        await editor.ReviewAsync();
        await Assertions.Expect(editor.Page.GetByTestId("effective-range")).ToContainTextAsync("Keeps 0:01.000 to 0:03.000");
        await Assertions.Expect(editor.Review).ToContainTextAsync("Starts 0:00.500 before your start");
        await Assertions.Expect(editor.Page.GetByTestId("method")).ToContainTextAsync("Keeps the original quality");

        await editor.ExportAsync();
        var exported = await editor.SaveAsync("sample (trimmed).mp4");
        var bytes = await File.ReadAllBytesAsync(exported, cancellationToken);
        await Assert.That(bytes.Length).IsLessThan((int)new FileInfo(EditorSession.SampleFixture).Length);
        await Assert.That(Encoding.ASCII.GetString(bytes, 4, 4)).IsEqualTo("ftyp");

        // Stream copy keeps whole packets from the keyframe at 1 s, so it may run a little past 3 s but never ends
        // before it.
        await editor.OpenAsync(exported, new Regex(@"^0:02\.[0-3]\d\d$"));
        await Assertions.Expect(editor.Page.GetByLabel("Video details")).ToContainTextAsync("h264 320×180, aac");
        await Assert.That(editor.PageErrors).IsEmpty();
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task PreciseCutKeepsExactlyTheRange(bool crossOriginIsolated, CancellationToken cancellationToken)
    {
        await using var editor = await EditorSession.StartAsync(crossOriginIsolated, cancellationToken);
        await editor.OpenAsync(EditorSession.SampleFixture, "0:04.022");

        await editor.SetRangeAsync("1.5", "3");
        await editor.ChoosePreciseCutAsync();
        await editor.ReviewAsync();
        await Assertions.Expect(editor.Page.GetByTestId("effective-range")).ToContainTextAsync("Keeps 0:01.500 to 0:03.000");
        await Assertions.Expect(editor.Page.GetByTestId("method")).ToContainTextAsync("Re-encodes the video with H.264");

        await editor.ExportAsync();
        var exported = await editor.SaveAsync("sample (trimmed).mp4");

        // FFmpeg 5 counts the AAC encoder delay of copied audio, which can add one audio frame.
        await editor.OpenAsync(exported, new Regex(@"^0:01\.5[0-4]\d$"));
        await Assertions.Expect(editor.Page.GetByLabel("Video details")).ToContainTextAsync("h264 320×180, aac");
        await Assert.That(editor.PageErrors).IsEmpty();
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task SizeLimitIsMetToTheByte(bool crossOriginIsolated, CancellationToken cancellationToken)
    {
        const long limit = 80_000;
        await using var editor = await EditorSession.StartAsync(crossOriginIsolated, cancellationToken);
        await editor.OpenAsync(EditorSession.LongFixture, "0:20.000");

        await editor.SetRangeAsync("2", "8");
        await editor.LimitSizeAsync("0.08", "MB");
        await editor.ReviewAsync();
        await Assertions.Expect(editor.Page.GetByTestId("method")).ToContainTextAsync("Re-encoding is needed");
        await Assertions.Expect(editor.Review).ToContainTextAsync("exact limit of 80,000 bytes");

        await editor.ExportAsync();
        var exported = await editor.SaveAsync("long (trimmed).mp4");

        await Assert.That(new FileInfo(exported).Length).IsLessThanOrEqualTo(limit);
        await editor.OpenAsync(exported, new Regex(@"^0:06\.0[0-4]\d$"));
        await Assertions.Expect(editor.Page.GetByLabel("Video details")).ToContainTextAsync("h264 480×270, aac");
        await Assert.That(editor.PageErrors).IsEmpty();
    }

    [Test]
    public async Task ImpossibleSizeLimitIsReportedWithoutAFile(CancellationToken cancellationToken)
    {
        await using var editor = await EditorSession.StartAsync(crossOriginIsolated: false, cancellationToken);
        await editor.OpenAsync(EditorSession.LongFixture, "0:20.000");

        await editor.ChoosePreciseCutAsync();
        await editor.LimitSizeAsync("0.01", "MB");
        await editor.ReviewAsync();
        await editor.StartExportAsync();

        await Assertions.Expect(editor.Status).ToContainTextAsync("can't fit in 10 KiB. Allow at least");
        await Assertions.Expect(editor.Page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Save ") })).ToHaveCountAsync(0);
        await Assert.That(editor.PageErrors).IsEmpty();
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task CancelledExportLeavesTheNextOneWorking(bool crossOriginIsolated, CancellationToken cancellationToken)
    {
        await using var editor = await EditorSession.StartAsync(crossOriginIsolated, cancellationToken);
        await editor.OpenAsync(EditorSession.LongFixture, "0:20.000");

        await editor.ChoosePreciseCutAsync();
        await editor.ReviewAsync();
        await editor.StartExportAsync();
        await Assertions.Expect(editor.Status).ToHaveTextAsync("Encoding…", new() { Timeout = TestBrowser.FfmpegTimeoutMilliseconds });
        await editor.Page.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Assertions.Expect(editor.Status).ToHaveTextAsync("Export cancelled.", new() { Timeout = TestBrowser.FfmpegTimeoutMilliseconds });

        await editor.SetRangeAsync("0", "2");
        await editor.ReviewAsync();
        await editor.ExportAsync();
        var exported = await editor.SaveAsync("long (trimmed).mp4");

        await editor.OpenAsync(exported, new Regex(@"^0:02\.0[0-4]\d$"));
        await Assert.That(editor.PageErrors).IsEmpty();
    }

    [Test]
    public async Task TimelineShowsTheClipAndSeeksThePreviewWithoutChangingTheRange(CancellationToken cancellationToken)
    {
        await using var editor = await EditorSession.StartAsync(crossOriginIsolated: false, cancellationToken);
        await editor.OpenAsync(EditorSession.SampleFixture, "0:04.022");
        var track = editor.Page.Locator(".timeline-track");
        // CI's Chromium has no H.264 decoder, so there is no footage to seek or draw.
        var decodes = await editor.Page.EvaluateAsync<bool>("() => document.createElement('video').canPlayType('video/mp4; codecs=\"avc1.42E01E\"') !== ''");
        Skip.When(!decodes && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI")), "This browser can't decode H.264.");

        await editor.Page.WaitForFunctionAsync("""
            () => {
                const canvas = document.querySelector(".timeline-film");
                const last = canvas.getContext("2d").getImageData(canvas.width - 5, canvas.height / 2, 1, 1).data;
                return last[3] === 255;
            }
            """);

        var bounds = (await track.BoundingBoxAsync())!;
        await track.ClickAsync(new() { Position = new() { X = bounds.Width / 2, Y = bounds.Height / 2 } });
        await Assertions.Expect(editor.Page.GetByText("Preview at")).ToContainTextAsync(new Regex(@"0:02\.0[01]\d$"));
        await Assert.That(await editor.Page.GetByLabel("Preview", new() { Exact = true }).EvaluateAsync<double>("video => video.currentTime"))
            .IsBetween(2.0, 2.02);
        await Assertions.Expect(editor.Page.GetByLabel("Start time")).ToHaveValueAsync("0:00.000");
        await Assertions.Expect(editor.Page.GetByLabel("End time")).ToHaveValueAsync("0:04.022");
        await Assert.That(editor.PageErrors).IsEmpty();
    }

    [Test]
    public async Task KeyboardMovesTheTrimHandlesByFrames(CancellationToken cancellationToken)
    {
        await using var editor = await EditorSession.StartAsync(crossOriginIsolated: false, cancellationToken);
        await editor.OpenAsync(EditorSession.SampleFixture, "0:04.022");
        var start = editor.Page.GetByRole(AriaRole.Slider, new() { Name = "Start", Exact = true });
        var end = editor.Page.GetByRole(AriaRole.Slider, new() { Name = "End", Exact = true });

        // The fixture runs at 30 frames per second, so each arrow key press moves a handle 33 ms.
        await start.FocusAsync();
        for (var press = 0; press < 3; press++)
        {
            await start.PressAsync("ArrowRight");
        }

        await Assertions.Expect(editor.Page.GetByLabel("Start time")).ToHaveValueAsync("0:00.099");
        await Assertions.Expect(start).ToHaveAttributeAsync("aria-valuetext", "0:00.099");

        // Home would put the end before the start, so it stops one frame after it.
        await end.FocusAsync();
        await end.PressAsync("Home");
        await Assertions.Expect(editor.Page.GetByLabel("End time")).ToHaveValueAsync("0:00.132");
        await Assertions.Expect(end).ToHaveValueAsync("132");
        await end.PressAsync("ArrowRight");
        await Assertions.Expect(editor.Page.GetByLabel("End time")).ToHaveValueAsync("0:00.165");

        await end.PressAsync("End");
        await Assertions.Expect(editor.Page.GetByLabel("End time")).ToHaveValueAsync("0:04.022");
        await Assert.That(editor.PageErrors).IsEmpty();
    }
}
