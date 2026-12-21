using System.Text.Json;
using System.Text.Json.Serialization;
using BangerClips.Desktop.Files;

namespace BangerClips.Desktop.Bridge;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(BridgeRequest))]
[JsonSerializable(typeof(BridgeMessage))]
[JsonSerializable(typeof(RunJobPayload))]
[JsonSerializable(typeof(IdPayload))]
[JsonSerializable(typeof(OpenedFileResult))]
[JsonSerializable(typeof(JobOutcomeResult))]
[JsonSerializable(typeof(SaveResult))]
[JsonSerializable(typeof(ScannedFolder))]
[JsonSerializable(typeof(FileStateResult))]
[JsonSerializable(typeof(DestinationResult))]
[JsonSerializable(typeof(SaveToPayload))]
[JsonSerializable(typeof(AgentAccessPayload))]
[JsonSerializable(typeof(AgentResultPayload))]
[JsonSerializable(typeof(bool))]
internal sealed partial class BridgeJsonContext : JsonSerializerContext;
