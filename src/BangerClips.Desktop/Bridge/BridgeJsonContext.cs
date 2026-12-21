using System.Text.Json;
using System.Text.Json.Serialization;
using BangerClips.Core.Agents;
using BangerClips.Desktop.Files;
using BangerClips.Desktop.Updates;

namespace BangerClips.Desktop.Bridge;

[JsonSourceGenerationOptions(
    JsonSerializerDefaults.Web,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    Converters = [typeof(CamelCaseEnumConverter<UpdateState>)])]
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
[JsonSerializable(typeof(UpdateStatus))]
[JsonSerializable(typeof(UpdateChecksPayload))]
[JsonSerializable(typeof(bool))]
internal sealed partial class BridgeJsonContext : JsonSerializerContext;
