using System.Text.Json;
using BangerClips.Web.Tests.Support;
using Microsoft.Playwright;
using TUnit.Assertions.Enums;

namespace BangerClips.Web.Tests.Integration;

/// <summary>Calls the editor's tools through the browser's own WebMCP registry, the way an agent in the browser does.</summary>
[IntegrationTest]
public sealed class AgentToolsTests
{
    private const string AccessLabel = "Let AI agents use the trim editor";

    [Test]
    public async Task ToolsUpdateTheLiveDraftOnlyWhileAccessIsOnAndNeverExport(CancellationToken cancellationToken)
    {
        await using var editor = await EditorSession.StartAsync(crossOriginIsolated: false, cancellationToken, webMcp: true);
        // CI's pinned Chromium may predate WebMCP; the installed browser used locally has it.
        Skip.When(!await editor.HasWebMcpAsync() && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI")), "This browser has no WebMCP.");
        var page = editor.Page;
        await Assert.That(await editor.ListWebMcpToolsAsync()).IsEmpty();

        await editor.OpenAsync(EditorSession.SampleFixture, "0:04.022");
        await editor.OpenSettingsAsync();
        await page.Locator("label", new() { HasText = AccessLabel }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = AccessLabel })).ToBeCheckedAsync();
        await Assert.That(await editor.ListWebMcpToolsAsync())
            .IsEquivalentTo(["get_editor_state", "get_trim_suggestion", "prepare_export", "set_trim_range"], CollectionOrdering.Matching);

        var (stateOk, stateText) = await editor.CallWebMcpToolAsync("get_editor_state", new { });
        await Assert.That(stateOk).IsTrue();
        var clip = JsonDocument.Parse(stateText).RootElement.GetProperty("currentClip");
        await Assert.That(clip.GetProperty("name").GetString()).IsEqualTo("sample.mp4");
        await Assert.That(clip.GetProperty("durationMilliseconds").GetInt64()).IsEqualTo(4_022);
        var clipId = clip.GetProperty("id").GetString()!;

        var (setOk, setText) = await editor.CallWebMcpToolAsync("set_trim_range", new { clipId, startMilliseconds = 1_500, endMilliseconds = 3_000 });
        await Assert.That(setOk).IsTrue();
        await Assert.That(JsonDocument.Parse(setText).RootElement.GetProperty("draftRange").GetProperty("startMilliseconds").GetInt64()).IsEqualTo(1_500);
        await Assertions.Expect(page.GetByLabel("Start time")).ToHaveValueAsync("0:01.500");
        await Assertions.Expect(page.GetByLabel("End time")).ToHaveValueAsync("0:03.000");
        await Assertions.Expect(editor.Status).ToContainTextAsync("An agent set the range to 0:01.500–0:03.000");

        var (tooLongOk, tooLongText) = await editor.CallWebMcpToolAsync("set_trim_range", new { clipId, startMilliseconds = 0, endMilliseconds = 60_000 });
        await Assert.That(tooLongOk).IsFalse();
        await Assert.That(tooLongText).Contains("at most the clip's duration, 4022 ms");
        await Assertions.Expect(page.GetByLabel("End time")).ToHaveValueAsync("0:03.000");

        var (staleOk, staleText) = await editor.CallWebMcpToolAsync("set_trim_range", new { clipId = Guid.NewGuid(), startMilliseconds = 0, endMilliseconds = 1_000 });
        await Assert.That(staleOk).IsFalse();
        await Assert.That(staleText).Contains("no longer open");

        var (suggestionOk, suggestionText) = await editor.CallWebMcpToolAsync("get_trim_suggestion", new { clipId });
        await Assert.That(suggestionOk).IsTrue();
        var suggestion = JsonDocument.Parse(suggestionText).RootElement;
        await Assert.That(suggestion.GetProperty("suggestion").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(suggestion.GetProperty("summary").GetString()).IsEqualTo("No inactive footage found at the start or end.");

        var (prepareOk, prepareText) = await editor.CallWebMcpToolAsync("prepare_export", new { clipId, mode = "precise" });
        await Assert.That(prepareOk).IsTrue();
        var prepared = JsonDocument.Parse(prepareText).RootElement;
        await Assert.That(prepared.GetProperty("method").GetString()).IsEqualTo("encode");
        await Assert.That(prepared.GetProperty("effectiveRange").GetProperty("startMilliseconds").GetInt64()).IsEqualTo(1_500);
        await Assertions.Expect(page.GetByTestId("effective-range")).ToContainTextAsync("Keeps 0:01.500 to 0:03.000");
        await Assertions.Expect(page.GetByRole(AriaRole.Radio, new() { Name = "Precise cut" })).ToBeCheckedAsync();
        await Assertions.Expect(editor.Status).ToContainTextAsync("An agent prepared this export");
        await Assertions.Expect(page.GetByRole(AriaRole.Progressbar)).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { NameRegex = new("^Save ") })).ToHaveCountAsync(0);

        var (cappedOk, cappedText) = await editor.CallWebMcpToolAsync("prepare_export", new { clipId, mode = "streamCopy", maximumBytes = 150_000 });
        await Assert.That(cappedOk).IsTrue();
        await Assert.That(JsonDocument.Parse(cappedText).RootElement.GetProperty("maximumBytes").GetInt64()).IsEqualTo(150_000);
        await Assertions.Expect(page.GetByLabel("Maximum size")).ToHaveValueAsync("0.15");

        await editor.OpenSettingsAsync();
        await page.Locator("label", new() { HasText = AccessLabel }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = AccessLabel })).Not.ToBeCheckedAsync();
        await Assert.That(await editor.ListWebMcpToolsAsync()).IsEmpty();
        await Assert.That(editor.PageErrors).IsEmpty();
    }
}
