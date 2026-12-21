using System.Text.Json;

namespace BangerClips.Core.Agents;

/// <param name="InputSchema">A JSON Schema object for the arguments.</param>
/// <param name="ReadOnly">Whether the tool leaves the editor as it is.</param>
public sealed record AgentTool(string Name, string Title, string Description, JsonElement InputSchema, bool ReadOnly);
