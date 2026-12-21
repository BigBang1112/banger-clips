using System.Text.Json;

namespace BangerClips.Desktop.Bridge;

internal sealed record BridgeRequest(int Id, string Type, JsonElement Payload);
