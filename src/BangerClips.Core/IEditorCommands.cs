namespace BangerClips.Core;

public interface IEditorCommands
{
    ValueTask<EditorState> GetEditorStateAsync(CancellationToken cancellationToken);
    ValueTask<TrimSuggestion?> GetTrimSuggestionAsync(Guid clipId, CancellationToken cancellationToken);
    ValueTask<EditorClip> SetTrimRangeAsync(SetTrimRangeRequest request, CancellationToken cancellationToken);
    ValueTask<PreparedExport> PrepareExportAsync(PrepareExportRequest request, CancellationToken cancellationToken);
}
