using System.Text.Json;
using BangerClips.Core.Agents;
using BangerClips.Core.Tests.Support;
using TUnit.Assertions.Enums;

namespace BangerClips.Core.Tests.Unit;

[UnitTest]
public sealed class AgentToolsTests
{
    private static JsonElement Json(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private static readonly string Clip = RecordingEditor.ClipId.ToString();

    [Test]
    public async Task All_Always_DescribesTheFourEditorTools()
    {
        // Act
        var tools = AgentTools.All;

        // Assert
        await Assert.That(tools.Select(tool => tool.Name))
            .IsEquivalentTo(["get_editor_state", "get_trim_suggestion", "set_trim_range", "prepare_export"], CollectionOrdering.Matching);
        await Assert.That(tools.Where(tool => tool.ReadOnly).Select(tool => tool.Name))
            .IsEquivalentTo(["get_editor_state", "get_trim_suggestion"], CollectionOrdering.Matching);
        foreach (var tool in tools)
        {
            await Assert.That(tool.InputSchema.GetProperty("type").GetString()).IsEqualTo("object");
            await Assert.That(tool.InputSchema.GetProperty("additionalProperties").GetBoolean()).IsFalse();
            await Assert.That(tool.Description.Length).IsGreaterThan(80);
        }
    }

    [Test]
    public async Task All_SchemasOfToolsWithAClip_RequireItsId()
    {
        // Act
        var required = AgentTools.All
            .Where(tool => tool.Name != AgentTools.GetEditorState)
            .Select(tool => tool.InputSchema.GetProperty("required").EnumerateArray().Select(name => name.GetString()).ToArray())
            .ToArray();

        // Assert
        await Assert.That(required.All(names => names.Contains("clipId"))).IsTrue();
    }

    [Test]
    public async Task All_Serialized_KeepsTheShapeTheBrowserModuleChecks()
    {
        // Act
        var json = JsonSerializer.Serialize(AgentTools.All, AgentJsonContext.Default.IReadOnlyListAgentTool);

        // Assert
        var first = JsonDocument.Parse(json).RootElement[0];
        await Assert.That(first.GetProperty("name").GetString()).IsEqualTo("get_editor_state");
        await Assert.That(first.GetProperty("title").GetString()).IsEqualTo("Get editor state");
        await Assert.That(first.GetProperty("readOnly").GetBoolean()).IsTrue();
        await Assert.That(first.GetProperty("inputSchema").GetProperty("type").GetString()).IsEqualTo("object");
    }

    [Test]
    public async Task DispatchAsync_GetEditorStateWithoutArguments_DescribesTheClip()
    {
        // Act
        var result = await AgentTools.DispatchAsync(new RecordingEditor(), AgentTools.GetEditorState, default, CancellationToken.None);

        // Assert
        await Assert.That(result.IsError).IsFalse();
        await Assert.That(result.Text).IsEqualTo(
            """{"currentClip":{"id":"CLIP","name":"clip.mp4","durationMilliseconds":4000,"draftRange":{"startMilliseconds":0,"endMilliseconds":4000,"durationMilliseconds":4000}}}"""
                .Replace("CLIP", Clip, StringComparison.Ordinal));
    }

    [Test]
    public async Task DispatchAsync_SetTrimRange_PassesTheRangeToTheEditor()
    {
        // Arrange
        var editor = new RecordingEditor();

        // Act
        var result = await AgentTools.DispatchAsync(
            editor, AgentTools.SetTrimRange, Json($$"""{"clipId":"{{Clip}}","startMilliseconds":1500,"endMilliseconds":3000}"""), CancellationToken.None);

        // Assert
        await Assert.That(result.IsError).IsFalse();
        await Assert.That(editor.Draft).IsEqualTo(new TrimRange(1_500, 3_000));
        await Assert.That(JsonDocument.Parse(result.Text).RootElement.GetProperty("draftRange").GetProperty("endMilliseconds").GetInt64()).IsEqualTo(3_000);
    }

    [Test]
    [Arguments(-1, 1_000)]
    [Arguments(2_000, 2_000)]
    [Arguments(3_000, 1_000)]
    public async Task DispatchAsync_SetTrimRangeOutOfOrder_RefusesWithTheRule(long start, long end)
    {
        // Arrange
        var editor = new RecordingEditor();

        // Act
        var result = await AgentTools.DispatchAsync(
            editor, AgentTools.SetTrimRange, Json($$"""{"clipId":"{{Clip}}","startMilliseconds":{{start}},"endMilliseconds":{{end}}}"""), CancellationToken.None);

        // Assert
        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.Text).IsEqualTo("startMilliseconds must be at least 0, and endMilliseconds must come after it.");
        await Assert.That(editor.Requests).IsEmpty();
    }

    [Test]
    [Arguments("""{"startMilliseconds":0,"endMilliseconds":1000}""")]
    [Arguments("""{"clipId":"not-a-guid","startMilliseconds":0,"endMilliseconds":1000}""")]
    [Arguments("""{"clipId":"4b7e2f1a-9c3d-4e5f-8a6b-1c2d3e4f5a6b","startMilliseconds":"0","endMilliseconds":1000}""")]
    [Arguments("""{"clipId":"4b7e2f1a-9c3d-4e5f-8a6b-1c2d3e4f5a6b","startMilliseconds":0,"endMilliseconds":1000,"speed":2}""")]
    [Arguments("""[1, 2]""")]
    public async Task DispatchAsync_ArgumentsOutsideTheSchema_AreRefused(string arguments)
    {
        // Arrange
        var editor = new RecordingEditor();

        // Act
        var result = await AgentTools.DispatchAsync(editor, AgentTools.SetTrimRange, Json(arguments), CancellationToken.None);

        // Assert
        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.Text).StartsWith("The arguments don't match the input schema of set_trim_range");
        await Assert.That(editor.Requests).IsEmpty();
    }

    [Test]
    public async Task DispatchAsync_MissingArgumentsForAClipTool_AreRefused()
    {
        // Act
        var result = await AgentTools.DispatchAsync(new RecordingEditor(), AgentTools.GetTrimSuggestion, default, CancellationToken.None);

        // Assert
        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.Text).Contains("clipId");
    }

    [Test]
    public async Task DispatchAsync_GetTrimSuggestion_ReturnsTheSuggestionAndSummary()
    {
        // Act
        var result = await AgentTools.DispatchAsync(new RecordingEditor(), AgentTools.GetTrimSuggestion, Json($$"""{"clipId":"{{Clip}}"}"""), CancellationToken.None);

        // Assert
        var json = JsonDocument.Parse(result.Text).RootElement;
        await Assert.That(json.GetProperty("summary").GetString()).IsEqualTo("Inactive for the first 2.5 s (black).");
        await Assert.That(json.GetProperty("suggestion").GetProperty("effectiveRange").GetProperty("startMilliseconds").GetInt64()).IsEqualTo(1_000);
        await Assert.That(json.GetProperty("suggestion").GetProperty("estimatedSavingsBytes").GetInt64()).IsEqualTo(12_000);
    }

    [Test]
    public async Task DispatchAsync_PrepareExport_ReadsAndWritesCamelCaseModes()
    {
        // Arrange
        var editor = new RecordingEditor();

        // Act
        var result = await AgentTools.DispatchAsync(
            editor, AgentTools.PrepareExport, Json($$"""{"clipId":"{{Clip}}","mode":"precise","maximumBytes":150000}"""), CancellationToken.None);

        // Assert
        await Assert.That(editor.Requests.Single()).IsEqualTo(new PrepareExportRequest(RecordingEditor.ClipId, CutMode.Precise, 150_000));
        var json = JsonDocument.Parse(result.Text).RootElement;
        await Assert.That(json.GetProperty("mode").GetString()).IsEqualTo("precise");
        await Assert.That(json.GetProperty("method").GetString()).IsEqualTo("streamCopy");
    }

    [Test]
    [Arguments("""{"clipId":"4b7e2f1a-9c3d-4e5f-8a6b-1c2d3e4f5a6b","mode":1}""", "input schema")]
    [Arguments("""{"clipId":"4b7e2f1a-9c3d-4e5f-8a6b-1c2d3e4f5a6b","mode":"lossless"}""", "input schema")]
    [Arguments("""{"clipId":"4b7e2f1a-9c3d-4e5f-8a6b-1c2d3e4f5a6b","mode":"streamCopy","maximumBytes":0}""", "maximumBytes must be at least 1.")]
    public async Task DispatchAsync_PrepareExportWithBadSettings_IsRefused(string arguments, string reason)
    {
        // Arrange
        var editor = new RecordingEditor();

        // Act
        var result = await AgentTools.DispatchAsync(editor, AgentTools.PrepareExport, Json(arguments), CancellationToken.None);

        // Assert
        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.Text).Contains(reason);
        await Assert.That(editor.Requests).IsEmpty();
    }

    [Test]
    public async Task DispatchAsync_EditorRefuses_PassesItsReasonOn()
    {
        // Act
        var result = await AgentTools.DispatchAsync(new RecordingEditor(AgentTools.AccessOff), AgentTools.GetEditorState, default, CancellationToken.None);

        // Assert
        await Assert.That(result).IsEqualTo(AgentToolResult.Failure(AgentTools.AccessOff));
    }

    [Test]
    public async Task DispatchAsync_UnknownTool_IsRefused()
    {
        // Act
        var result = await AgentTools.DispatchAsync(new RecordingEditor(), "export_now", default, CancellationToken.None);

        // Assert
        await Assert.That(result).IsEqualTo(AgentToolResult.Failure("BangerClips has no tool named 'export_now'."));
    }
}
