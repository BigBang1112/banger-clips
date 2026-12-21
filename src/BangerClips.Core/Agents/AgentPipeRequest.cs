using System.Text.Json;

namespace BangerClips.Core.Agents;

/// <summary>One tool call sent from the MCP companion to the desktop app.</summary>
public sealed record AgentPipeRequest(string Tool, JsonElement Arguments);
