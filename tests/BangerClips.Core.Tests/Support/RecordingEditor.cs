using BangerClips.Core.Agents;
using BangerClips.Core.Exports;

namespace BangerClips.Core.Tests.Support;

/// <summary>An editor with one open clip that records what tools asked of it, or refuses everything.</summary>
internal sealed class RecordingEditor(string? refusal = null) : IEditorCommands
{
    public static readonly Guid ClipId = Guid.Parse("4b7e2f1a-9c3d-4e5f-8a6b-1c2d3e4f5a6b");

    public List<object> Requests { get; } = [];

    public TrimRange Draft { get; private set; } = new(0, 4_000);

    private void Check()
    {
        if (refusal is not null)
        {
            throw new AgentToolException(refusal);
        }
    }

    public ValueTask<EditorState> GetEditorStateAsync(CancellationToken cancellationToken)
    {
        Check();
        return ValueTask.FromResult(new EditorState(new EditorClip(ClipId, "clip.mp4", 4_000, Draft)));
    }

    public ValueTask<TrimSuggestionResult> GetTrimSuggestionAsync(Guid clipId, CancellationToken cancellationToken)
    {
        Check();
        Requests.Add(clipId);
        var suggestion = new TrimSuggestion(new TrimRange(2_000, 4_000), new TrimRange(1_000, 4_000), "Inactive for the first 2.5 s (black).", 12_000);
        return ValueTask.FromResult(new TrimSuggestionResult(clipId, suggestion, suggestion.Reason));
    }

    public ValueTask<EditorClip> SetTrimRangeAsync(SetTrimRangeRequest request, CancellationToken cancellationToken)
    {
        Check();
        Requests.Add(request);
        Draft = request.Range;
        return ValueTask.FromResult(new EditorClip(request.ClipId, "clip.mp4", 4_000, Draft));
    }

    public ValueTask<PreparedExport> PrepareExportAsync(PrepareExportRequest request, CancellationToken cancellationToken)
    {
        Check();
        Requests.Add(request);
        return ValueTask.FromResult(new PreparedExport(request.ClipId, Draft, request.PreferredMode, request.MaximumBytes, ExportMethod.StreamCopy, 50_000));
    }
}
