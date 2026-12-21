using System.Text.Json;
using BangerClips.Core.Agents;
using BangerClips.Mcp.Tests.Support;
using ModelContextProtocol.Protocol;
using TUnit.Assertions.Enums;

namespace BangerClips.Mcp.Tests.Integration;

/// <summary>Talks to the companion over stdio with the official MCP client, with a stand-in for the desktop app.</summary>
[IntegrationTest]
public sealed class CompanionTests
{
    private static string Text(CallToolResult result) => ((TextContentBlock)result.Content.Single()).Text;

    [Test]
    public async Task ToolCallsAreForwardedToTheAppAndItsAnswersReturned(CancellationToken cancellationToken)
    {
        await using var app = new StandInApp(request => request.Tool == AgentTools.SetTrimRange
            ? AgentToolResult.Failure("That clip is no longer open.")
            : new AgentToolResult(false, """{"currentClip":null}"""));
        await using var client = await Companion.ConnectAsync(app.PipeName, cancellationToken);

        var tools = await client.ListToolsAsync(cancellationToken: cancellationToken);
        await Assert.That(tools.Select(tool => tool.Name))
            .IsEquivalentTo(["get_editor_state", "get_trim_suggestion", "set_trim_range", "prepare_export"], CollectionOrdering.Matching);
        await Assert.That(tools[2].JsonSchema.GetProperty("required").GetArrayLength()).IsEqualTo(3);

        var state = await client.CallToolAsync(AgentTools.GetEditorState, cancellationToken: cancellationToken);
        await Assert.That(state.IsError ?? false).IsFalse();
        await Assert.That(Text(state)).IsEqualTo("""{"currentClip":null}""");

        var refused = await client.CallToolAsync(
            AgentTools.SetTrimRange,
            new Dictionary<string, object?> { ["clipId"] = "4b7e2f1a-9c3d-4e5f-8a6b-1c2d3e4f5a6b", ["startMilliseconds"] = 0, ["endMilliseconds"] = 1_000 },
            cancellationToken: cancellationToken);
        await Assert.That(refused.IsError ?? false).IsTrue();
        await Assert.That(Text(refused)).IsEqualTo("That clip is no longer open.");

        var forwarded = app.Requests.ToArray();
        await Assert.That(forwarded.Select(request => request.Tool)).IsEquivalentTo([AgentTools.GetEditorState, AgentTools.SetTrimRange], CollectionOrdering.Matching);
        await Assert.That(forwarded[0].Arguments.GetRawText()).IsEqualTo("{}");
        await Assert.That(forwarded[1].Arguments.GetProperty("endMilliseconds").GetInt64()).IsEqualTo(1_000);
    }

    [Test]
    public async Task WithoutTheAppEveryCallSaysItIsNotRunning(CancellationToken cancellationToken)
    {
        await using var client = await Companion.ConnectAsync($"BangerClips.Tests.{Guid.NewGuid():N}", cancellationToken);

        var tools = await client.ListToolsAsync(cancellationToken: cancellationToken);
        var result = await client.CallToolAsync(AgentTools.GetEditorState, cancellationToken: cancellationToken);

        await Assert.That(tools.Count).IsEqualTo(4);
        await Assert.That(result.IsError ?? false).IsTrue();
        await Assert.That(Text(result)).IsEqualTo(EditorPipeClient.NotRunning);
    }
}
