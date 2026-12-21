using System.Text.Json;
using BangerClips.Core.Agents;
using BangerClips.Mcp.Tests.Support;
using TUnit.Assertions.Enums;

namespace BangerClips.Mcp.Tests.Unit;

[UnitTest]
public sealed class McpToolsTests
{
    [Test]
    public async Task List_Always_OffersTheSameToolsAndSchemasAsTheBrowser()
    {
        // Act
        var tools = McpTools.List().Tools;

        // Assert
        await Assert.That(tools.Select(tool => tool.Name)).IsEquivalentTo(AgentTools.All.Select(tool => tool.Name), CollectionOrdering.Matching);
        foreach (var (tool, source) in tools.Zip(AgentTools.All))
        {
            await Assert.That(tool.InputSchema.GetRawText()).IsEqualTo(source.InputSchema.GetRawText());
            await Assert.That(tool.Description).IsEqualTo(source.Description);
            await Assert.That(tool.Annotations?.ReadOnlyHint).IsEqualTo(source.ReadOnly);
            await Assert.That(tool.Annotations?.DestructiveHint ?? true).IsFalse();
            await Assert.That(tool.Annotations?.OpenWorldHint ?? true).IsFalse();
        }
    }

    [Test]
    public async Task ToResult_Refusal_IsAnErrorResultWithTheReason()
    {
        // Act
        var result = McpTools.ToResult(AgentToolResult.Failure("Agent access is off."));

        // Assert
        await Assert.That(result.IsError ?? false).IsTrue();
        await Assert.That(((ModelContextProtocol.Protocol.TextContentBlock)result.Content.Single()).Text).IsEqualTo("Agent access is off.");
    }

    [Test]
    public async Task Arguments_Map_BecomesOneObject()
    {
        // Arrange
        using var start = JsonDocument.Parse("1500");
        using var clip = JsonDocument.Parse("\"abc\"");

        // Act
        var arguments = McpTools.Arguments(new Dictionary<string, JsonElement> { ["clipId"] = clip.RootElement, ["startMilliseconds"] = start.RootElement });

        // Assert
        await Assert.That(arguments.GetRawText()).IsEqualTo("""{"clipId":"abc","startMilliseconds":1500}""");
    }

    [Test]
    public async Task Arguments_None_BecomeAnEmptyObject()
    {
        // Act
        var arguments = McpTools.Arguments(null);

        // Assert
        await Assert.That(arguments.GetRawText()).IsEqualTo("{}");
    }
}
