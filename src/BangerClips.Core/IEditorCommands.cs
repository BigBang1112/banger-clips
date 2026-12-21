namespace BangerClips.Core;

/// <summary>What agents may do with the live editor. Implementations throw <see cref="Agents.AgentToolException"/> for refusals worded for the agent.</summary>
public interface IEditorCommands
{
    ValueTask<EditorState> GetEditorStateAsync(CancellationToken cancellationToken);

    ValueTask<TrimSuggestionResult> GetTrimSuggestionAsync(Guid clipId, CancellationToken cancellationToken);

    ValueTask<EditorClip> SetTrimRangeAsync(SetTrimRangeRequest request, CancellationToken cancellationToken);

    /// <summary>Plans the export and shows it for review; only the user can start it.</summary>
    ValueTask<PreparedExport> PrepareExportAsync(PrepareExportRequest request, CancellationToken cancellationToken);
}
