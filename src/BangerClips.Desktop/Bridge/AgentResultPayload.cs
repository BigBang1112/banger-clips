namespace BangerClips.Desktop.Bridge;

/// <param name="CallId">The ID of the <c>agentCall</c> message this answers.</param>
internal sealed record AgentResultPayload(int CallId, bool IsError, string Text);
