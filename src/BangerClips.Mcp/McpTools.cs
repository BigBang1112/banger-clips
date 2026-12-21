using System.Text.Json;
using BangerClips.Core.Agents;
using ModelContextProtocol.Protocol;

namespace BangerClips.Mcp;

/// <summary>Describes BangerClips's agent tools in MCP terms and turns their results into MCP results.</summary>
internal static class McpTools
{
    public static ListToolsResult List() => new() { Tools = [.. AgentTools.All.Select(ToProtocol)] };

    public static Tool ToProtocol(AgentTool tool)
    {
        ArgumentNullException.ThrowIfNull(tool);
        return new Tool
        {
            Name = tool.Name,
            Title = tool.Title,
            Description = tool.Description,
            InputSchema = tool.InputSchema,
            Annotations = new ToolAnnotations
            {
                Title = tool.Title,
                ReadOnlyHint = tool.ReadOnly,
                // Every tool sets the same draft or plan when called twice, and none deletes anything or leaves the app.
                DestructiveHint = false,
                IdempotentHint = true,
                OpenWorldHint = false,
            },
        };
    }

    public static CallToolResult ToResult(AgentToolResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new CallToolResult { Content = [new TextContentBlock { Text = result.Text }], IsError = result.IsError };
    }

    /// <summary>Gathers MCP's argument map into one object, the shape the editor reads.</summary>
    public static JsonElement Arguments(IDictionary<string, JsonElement>? arguments)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            foreach (var (name, value) in arguments ?? new Dictionary<string, JsonElement>())
            {
                writer.WritePropertyName(name);
                value.WriteTo(writer);
            }

            writer.WriteEndObject();
        }

        using var document = JsonDocument.Parse(buffer.ToArray());
        return document.RootElement.Clone();
    }
}
