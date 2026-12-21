using System.Text.Json;
using System.Text.Json.Serialization;
using BangerClips.Core.Exports;

namespace BangerClips.Core.Agents;

// Agents write the arguments, so anything the schemas don't allow is refused rather than guessed at.
[JsonSourceGenerationOptions(
    JsonSerializerDefaults.Web,
    Converters = [typeof(CamelCaseEnumConverter<CutMode>), typeof(CamelCaseEnumConverter<ExportMethod>)],
    NumberHandling = JsonNumberHandling.Strict,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(ClipArguments))]
[JsonSerializable(typeof(SetTrimRangeArguments))]
[JsonSerializable(typeof(PrepareExportArguments))]
[JsonSerializable(typeof(EditorState))]
[JsonSerializable(typeof(EditorClip))]
[JsonSerializable(typeof(TrimSuggestionResult))]
[JsonSerializable(typeof(PreparedExport))]
[JsonSerializable(typeof(AgentToolResult))]
[JsonSerializable(typeof(AgentPipeRequest))]
[JsonSerializable(typeof(IReadOnlyList<AgentTool>))]
public sealed partial class AgentJsonContext : JsonSerializerContext;
