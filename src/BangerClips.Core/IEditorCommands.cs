namespace BangerClips.Core;

public interface IEditorCommands
{
    ValueTask<EditorState> GetEditorStateAsync(CancellationToken cancellationToken);
    ValueTask<TrimSuggestion?> GetTrimSuggestionAsync(Guid clipId, CancellationToken cancellationToken);
    ValueTask<EditorClip> SetTrimRangeAsync(SetTrimRangeRequest request, CancellationToken cancellationToken);
    ValueTask<PreparedExport> PrepareExportAsync(PrepareExportRequest request, CancellationToken cancellationToken);
}

public sealed record EditorState(EditorClip? CurrentClip);
public sealed record EditorClip(Guid Id, string Name, long DurationMilliseconds, TrimRange DraftRange);
public sealed record TrimSuggestion(TrimRange RequestedRange, TrimRange EffectiveRange, string Reason, long? EstimatedSavingsBytes);
public sealed record SetTrimRangeRequest(Guid ClipId, TrimRange Range);
public sealed record PrepareExportRequest(Guid ClipId, RenderMode PreferredMode, long? MaximumBytes);
public sealed record PreparedExport(Guid ClipId, TrimRange EffectiveRange, RenderMode Mode, long? MaximumBytes);

public enum RenderMode
{
    StreamCopy,
    Precise
}
