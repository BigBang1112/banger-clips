using System.Text.Json;

namespace BangerClips.Desktop.Bridge;

/// <summary>What the host sends the editor: a response to request <see cref="Id"/>, or progress of that request.</summary>
internal sealed record BridgeMessage(
    string Kind,
    int Id,
    bool? Ok = null,
    JsonElement? Result = null,
    string? Error = null,
    double? OutputMicroseconds = null,
    string? Tool = null,
    JsonElement? Arguments = null)
{
    public static BridgeMessage Success(int id, JsonElement result) => new("response", id, Ok: true, Result: result);

    public static BridgeMessage Failure(int id, string error) => new("response", id, Ok: false, Error: error);

    /// <summary>A tool call for the editor page, which answers with an <c>agentResult</c> request.</summary>
    public static BridgeMessage AgentCall(int id, string tool, JsonElement arguments) =>
        new("agentCall", id, Tool: tool, Arguments: arguments);

    /// <summary>The update status, sent whenever it changes; it answers no request, so its ID is 0.</summary>
    public static BridgeMessage Update(JsonElement status) => new("updateStatus", 0, Result: status);

    public static BridgeMessage Progress(int id, TimeSpan written) =>
        new("progress", id, OutputMicroseconds: written.TotalMicroseconds);
}
