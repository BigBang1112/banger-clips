using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace BangerClips.Core.Agents;

/// <summary>
/// The tools agents get over WebMCP and over the desktop app's MCP companion. Both read these definitions and run
/// calls through <see cref="DispatchAsync"/>, so the contracts match.
/// </summary>
public static class AgentTools
{
    public const string GetEditorState = "get_editor_state";
    public const string GetTrimSuggestion = "get_trim_suggestion";
    public const string SetTrimRange = "set_trim_range";
    public const string PrepareExport = "prepare_export";

    public const string AccessOff =
        "Agent access is off in BangerClips. Ask the user to turn on \u201cLet AI agents use the trim editor\u201d.";

    private const string ClipIdProperty = """
        "clipId": { "type": "string", "format": "uuid", "description": "The clip ID from get_editor_state." }
        """;

    public static IReadOnlyList<AgentTool> All { get; } =
    [
        new(
            GetEditorState,
            "Get editor state",
            "Describes the clip open in the BangerClips trim editor: its session ID, file name, duration, and the draft " +
            "range to keep, all in milliseconds. currentClip is null when no clip is open. The ID changes whenever the " +
            "user opens another clip, and the other tools take it to make sure they act on the clip you looked at.",
            Schema("""{ "type": "object", "properties": {}, "additionalProperties": false }"""),
            ReadOnly: true),
        new(
            GetTrimSuggestion,
            "Get trim suggestion",
            "Looks for black, frozen, or silent footage at the start and end of the open clip and suggests a lossless " +
            "cut that removes it. Returns the suggested range to keep, the range a lossless cut actually keeps (it " +
            "starts at a keyframe), the reason, and the estimated bytes saved. suggestion is null, with a summary, " +
            "when no cut is worth making. The draft is left as it is; apply a suggestion with set_trim_range. " +
            "Analysis decodes up to 40 s of the clip, so it can take a while.",
            Schema($$"""{ "type": "object", "properties": { {{ClipIdProperty}} }, "required": ["clipId"], "additionalProperties": false }"""),
            ReadOnly: true),
        new(
            SetTrimRange,
            "Set trim range",
            "Sets the draft range to keep in the open clip, in milliseconds from its start. The user sees the change " +
            "in the editor at once. Nothing is exported. Returns the clip with its new draft range.",
            Schema($$"""
                {
                    "type": "object",
                    "properties": {
                        {{ClipIdProperty}},
                        "startMilliseconds": { "type": "integer", "minimum": 0, "description": "Where the kept footage starts." },
                        "endMilliseconds": { "type": "integer", "minimum": 1, "description": "Where it ends; after the start and at most the clip's duration." }
                    },
                    "required": ["clipId", "startMilliseconds", "endMilliseconds"],
                    "additionalProperties": false
                }
                """),
            ReadOnly: false),
        new(
            PrepareExport,
            "Prepare export",
            "Prepares the export of the open clip's draft range and shows it to the user for review. Mode streamCopy " +
            "keeps the original quality and starts at the keyframe at or before the draft start; precise re-encodes " +
            "the video to start and end on the exact frames. maximumBytes caps the file size, re-encoding to fit when " +
            "needed. Returns the range that will be kept, the method, and the estimated size. The export starts only " +
            "when the user presses Export in BangerClips, and only the user can save it.",
            Schema($$"""
                {
                    "type": "object",
                    "properties": {
                        {{ClipIdProperty}},
                        "mode": { "type": "string", "enum": ["streamCopy", "precise"], "description": "streamCopy keeps the original quality; precise cuts on exact frames." },
                        "maximumBytes": { "type": ["integer", "null"], "minimum": 1, "description": "The largest file allowed, in bytes; omit for no limit." }
                    },
                    "required": ["clipId", "mode"],
                    "additionalProperties": false
                }
                """),
            ReadOnly: false),
    ];

    public static async ValueTask<AgentToolResult> DispatchAsync(
        IEditorCommands editor,
        string name,
        JsonElement arguments,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(name);
        var context = AgentJsonContext.Default;
        try
        {
            switch (name)
            {
                case GetEditorState:
                    return Success(await editor.GetEditorStateAsync(cancellationToken), context.EditorState);
                case GetTrimSuggestion:
                    var clip = Read(arguments, context.ClipArguments);
                    return Success(await editor.GetTrimSuggestionAsync(clip.ClipId, cancellationToken), context.TrimSuggestionResult);
                case SetTrimRange:
                    var range = Read(arguments, context.SetTrimRangeArguments);
                    var request = new SetTrimRangeRequest(range.ClipId, new TrimRange(range.StartMilliseconds, range.EndMilliseconds));
                    return Success(await editor.SetTrimRangeAsync(request, cancellationToken), context.EditorClip);
                case PrepareExport:
                    var export = Read(arguments, context.PrepareExportArguments);
                    if (export.MaximumBytes is <= 0)
                    {
                        return AgentToolResult.Failure("maximumBytes must be at least 1.");
                    }

                    return Success(
                        await editor.PrepareExportAsync(new PrepareExportRequest(export.ClipId, export.Mode, export.MaximumBytes), cancellationToken),
                        context.PreparedExport);
                default:
                    return AgentToolResult.Failure($"BangerClips has no tool named '{name}'.");
            }
        }
        catch (AgentToolException exception)
        {
            return AgentToolResult.Failure(exception.Message);
        }
        catch (ArgumentOutOfRangeException) when (name == SetTrimRange)
        {
            return AgentToolResult.Failure("startMilliseconds must be at least 0, and endMilliseconds must come after it.");
        }
        catch (JsonException exception)
        {
            return AgentToolResult.Failure($"The arguments don't match the input schema of {name}: {exception.Message}");
        }
    }

    private static JsonElement Schema(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    // Some agents send no arguments at all for a tool that needs them, which reads as an empty object.
    private static T Read<T>(JsonElement arguments, JsonTypeInfo<T> typeInfo) =>
        (arguments.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null
            ? JsonSerializer.Deserialize("{}", typeInfo)
            : arguments.Deserialize(typeInfo)) ??
        throw new JsonException("The arguments must be an object.");

    private static AgentToolResult Success<T>(T value, JsonTypeInfo<T> typeInfo) =>
        new(false, JsonSerializer.Serialize(value, typeInfo));
}
