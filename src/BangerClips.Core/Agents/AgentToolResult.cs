namespace BangerClips.Core.Agents;

/// <param name="Text">The result as JSON, or the reason the call failed.</param>
public sealed record AgentToolResult(bool IsError, string Text)
{
    public static AgentToolResult Failure(string reason) => new(true, reason);
}
