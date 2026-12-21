using BangerClips.Core.Tests.Support;

namespace BangerClips.Core.Tests.Unit;

[UnitTest]
public sealed class EditorContractsTests
{
    [Test]
    public async Task EditorContracts_ValidValues_PreserveProperties()
    {
        // Arrange
        var clipId = Guid.NewGuid();
        var requested = new TrimRange(100, 900);
        var effective = new TrimRange(0, 1_000);

        // Act
        var clip = new EditorClip(clipId, "clip.mp4", 2_000, requested);
        var state = new EditorState(clip);
        var suggestion = new TrimSuggestion(requested, effective, "Trimmed leading silence.", 128_000);
        var setRange = new SetTrimRangeRequest(clipId, requested);
        var prepareRequest = new PrepareExportRequest(clipId, CutMode.StreamCopy, 10_000_000);
        var prepared = new PreparedExport(clipId, effective, CutMode.Precise, 10_000_000, Exports.ExportMethod.EncodeToFit, null);

        // Assert
        await Assert.That(state.CurrentClip).IsEqualTo(clip);
        await Assert.That(clip.Name).IsEqualTo("clip.mp4");
        await Assert.That(clip.DurationMilliseconds).IsEqualTo(2_000);
        await Assert.That(clip.DraftRange).IsEqualTo(requested);
        await Assert.That(suggestion.RequestedRange).IsEqualTo(requested);
        await Assert.That(suggestion.EffectiveRange).IsEqualTo(effective);
        await Assert.That(suggestion.Reason).IsEqualTo("Trimmed leading silence.");
        await Assert.That(suggestion.EstimatedSavingsBytes).IsEqualTo(128_000);
        await Assert.That(setRange.ClipId).IsEqualTo(clipId);
        await Assert.That(setRange.Range).IsEqualTo(requested);
        await Assert.That(prepareRequest.PreferredMode).IsEqualTo(CutMode.StreamCopy);
        await Assert.That(prepareRequest.MaximumBytes).IsEqualTo(10_000_000);
        await Assert.That(prepared.EffectiveRange).IsEqualTo(effective);
        await Assert.That(prepared.Mode).IsEqualTo(CutMode.Precise);
    }
}
