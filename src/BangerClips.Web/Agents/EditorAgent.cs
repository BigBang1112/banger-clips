using System.Text.Json;
using BangerClips.Core;
using BangerClips.Core.Agents;
using Microsoft.JSInterop;

namespace BangerClips.Web.Agents;

/// <summary>
/// Where agent tool calls enter the editor. Calls are refused unless the user turned agent access on in this
/// session, and each goes to the trim editor that is open.
/// </summary>
public sealed class EditorAgent : IEditorCommands
{
    private IEditorCommands? editor;

    public bool Enabled { get; private set; }

    public event Action? Changed;

    public void Attach(IEditorCommands live) => editor = live;

    public void Detach(IEditorCommands live)
    {
        if (ReferenceEquals(editor, live))
        {
            editor = null;
        }
    }

    public void SetEnabled(bool enabled)
    {
        Enabled = enabled;
        Changed?.Invoke();
    }

    /// <returns>The <see cref="AgentToolResult"/> as JSON, which the browser module checks before passing it on.</returns>
    [JSInvokable]
    public async Task<string> CallToolAsync(string name, string argumentsJson)
    {
        AgentToolResult result;
        try
        {
            using var arguments = JsonDocument.Parse(argumentsJson);
            result = await AgentTools.DispatchAsync(this, name, arguments.RootElement, CancellationToken.None);
        }
        catch (JsonException)
        {
            result = AgentToolResult.Failure("The arguments must be a JSON object.");
        }

        return JsonSerializer.Serialize(result, AgentJsonContext.Default.AgentToolResult);
    }

    private IEditorCommands Live =>
        !Enabled ? throw new AgentToolException(AgentTools.AccessOff)
        : editor ?? throw new AgentToolException("The BangerClips trim editor is still loading.");

    public ValueTask<EditorState> GetEditorStateAsync(CancellationToken cancellationToken) =>
        Live.GetEditorStateAsync(cancellationToken);

    public ValueTask<TrimSuggestionResult> GetTrimSuggestionAsync(Guid clipId, CancellationToken cancellationToken) =>
        Live.GetTrimSuggestionAsync(clipId, cancellationToken);

    public ValueTask<EditorClip> SetTrimRangeAsync(SetTrimRangeRequest request, CancellationToken cancellationToken) =>
        Live.SetTrimRangeAsync(request, cancellationToken);

    public ValueTask<PreparedExport> PrepareExportAsync(PrepareExportRequest request, CancellationToken cancellationToken) =>
        Live.PrepareExportAsync(request, cancellationToken);
}
