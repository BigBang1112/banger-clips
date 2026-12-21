using BangerClips.Core;
using BangerClips.Core.Cleanup;
using BangerClips.Desktop.Ffmpeg;
using BangerClips.Desktop.Files;
using BangerClips.Desktop.Tests.Support;

namespace BangerClips.Desktop.Tests.Integration;

[IntegrationTest]
public sealed class ClipAnalyzerTests
{
    private static async Task<ClipAnalysis> AnalyzeAsync(string relativePath, CancellationToken cancellationToken)
    {
        var grants = new FileGrants();
        using var exports = new ExportStore();
        using var runner = new NativeJobRunner(FfmpegTools.Bundled, grants, exports);
        var path = Path.Combine(Fixtures.Clips, relativePath);
        return await new ClipAnalyzer(runner).AnalyzeAsync(grants.Grant(path).Id, Path.GetFileName(path), cancellationToken);
    }

    [Test]
    public async Task BlackSilentIntroIsSuggestedForCutting(CancellationToken cancellationToken)
    {
        var analysis = await AnalyzeAsync("intro.mp4", cancellationToken);

        await Assert.That(analysis.Suggestion).IsNotNull();
        await Assert.That(analysis.Suggestion!.RequestedRange).IsEqualTo(new TrimRange(2_000, 5_500));
        await Assert.That(analysis.Suggestion.EffectiveRange).IsEqualTo(new TrimRange(2_000, 5_500));
        await Assert.That(analysis.Suggestion.Reason).IsEqualTo("Inactive for the first 2.5 s (black, frozen, silent).");
        await Assert.That(analysis.Suggestion.EstimatedSavingsBytes ?? 0).IsGreaterThan(0);
    }

    [Test]
    public async Task FrozenSilentOutroIsSuggestedForCutting(CancellationToken cancellationToken)
    {
        var analysis = await AnalyzeAsync(Path.Combine("Session 2", "outro.mp4"), cancellationToken);

        await Assert.That(analysis.Suggestion).IsNotNull();
        await Assert.That(analysis.Suggestion!.RequestedRange).IsEqualTo(new TrimRange(0, 3_500));
        await Assert.That(analysis.Suggestion.Reason).IsEqualTo("Inactive for the last 3.0 s (frozen, silent).");
    }

    [Test]
    public async Task ActiveClipIsLeftAlone(CancellationToken cancellationToken)
    {
        var analysis = await AnalyzeAsync("steady.mp4", cancellationToken);

        await Assert.That(analysis.Suggestion).IsNull();
        await Assert.That(analysis.Summary).IsEqualTo("No inactive footage found at the start or end.");
    }

    [Test]
    public async Task UnreadableFileIsReported(CancellationToken cancellationToken)
    {
        await Assert.That(async () => await AnalyzeAsync(Path.Combine("Session 2", "broken.mp4"), cancellationToken))
            .Throws<InvalidDataException>();
    }
}
