using BangerClips.Core.Cleanup;
using BangerClips.Core.Media;
using BangerClips.Core.Tests.Support;

namespace BangerClips.Core.Tests.Unit;

[UnitTest]
public sealed class TrimAdvisorTests
{
    private static readonly MediaStreamInfo Video = new(0, "video", "h264", 160, 90, 30);
    private static readonly MediaStreamInfo Audio = new(1, "audio", "aac", null, null);

    private static MediaProbe Clip(long durationMilliseconds, bool hasAudio = true) =>
        new("mov,mp4,m4a,3gp,3g2,mj2", durationMilliseconds, 100_000, hasAudio ? [Video, Audio] : [Video]);

    private static MediaInterval Span(long start, long end) => new(start, end);

    [Test]
    public async Task Windows_UpToTwiceTheWindow_AnalyzesTheWholeClip()
    {
        // Act
        var windows = TrimAdvisor.Windows(40_000);

        // Assert
        await Assert.That(windows).IsEquivalentTo([new TrimRange(0, 40_000)]);
    }

    [Test]
    public async Task Windows_LongerClip_AnalyzesOnlyBothEnds()
    {
        // Act
        var windows = TrimAdvisor.Windows(90_000);

        // Assert
        await Assert.That(windows).IsEquivalentTo([new TrimRange(0, 20_000), new TrimRange(70_000, 90_000)]);
    }

    [Test]
    public async Task Windows_EmptyClip_Throws()
    {
        // Act & Assert
        await Assert.That(() => TrimAdvisor.Windows(0)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Suggest_BlackSilentStart_KeepsABufferBeforeTheActivity()
    {
        // Arrange
        var scan = new ActivityScan([Span(0, 2_500)], [Span(0, 2_500)], [Span(0, 2_500)]);

        // Act
        var advice = TrimAdvisor.Suggest(Clip(5_500), scan);

        // Assert
        await Assert.That(advice?.Range).IsEqualTo(new TrimRange(2_000, 5_500));
        await Assert.That(advice?.Reason).IsEqualTo("Inactive for the first 2.5 s (black, frozen, silent).");
    }

    [Test]
    public async Task Suggest_FrozenSilentEnd_KeepsABufferAfterTheActivity()
    {
        // Arrange
        var scan = new ActivityScan([], [Span(3_000, 6_000)], [Span(3_000, 6_000)]);

        // Act
        var advice = TrimAdvisor.Suggest(Clip(6_000), scan);

        // Assert
        await Assert.That(advice?.Range).IsEqualTo(new TrimRange(0, 3_500));
        await Assert.That(advice?.Reason).IsEqualTo("Inactive for the last 3.0 s (frozen, silent).");
    }

    [Test]
    public async Task Suggest_BothEnds_CutsBothAndGivesBothReasons()
    {
        // Arrange
        var scan = new ActivityScan([Span(0, 4_000)], [Span(16_000, 20_000)], [Span(0, 4_000), Span(16_000, 20_000)]);

        // Act
        var advice = TrimAdvisor.Suggest(Clip(20_000), scan);

        // Assert
        await Assert.That(advice?.Range).IsEqualTo(new TrimRange(3_500, 16_500));
        await Assert.That(advice?.Reason).IsEqualTo("Inactive for the first 4.0 s (black, silent). Inactive for the last 4.0 s (frozen, silent).");
    }

    [Test]
    public async Task Suggest_BlackButNotSilent_LeavesTheClipAlone()
    {
        // Arrange
        var scan = new ActivityScan([Span(0, 5_000)], [], []);

        // Act
        var advice = TrimAdvisor.Suggest(Clip(10_000), scan);

        // Assert
        await Assert.That(advice).IsNull();
    }

    [Test]
    public async Task Suggest_NoAudioStream_GoesByTheVideoAlone()
    {
        // Arrange
        var scan = new ActivityScan([Span(0, 3_000)], [], []);

        // Act
        var advice = TrimAdvisor.Suggest(Clip(10_000, hasAudio: false), scan);

        // Assert
        await Assert.That(advice?.Range).IsEqualTo(new TrimRange(2_500, 10_000));
        await Assert.That(advice?.Reason).IsEqualTo("Inactive for the first 3.0 s (black).");
    }

    [Test]
    public async Task Suggest_StretchesWithASmallGap_MergeIntoOne()
    {
        // Arrange
        var scan = new ActivityScan([Span(0, 1_500)], [Span(1_550, 3_000)], [Span(0, 3_000)]);

        // Act
        var advice = TrimAdvisor.Suggest(Clip(10_000), scan);

        // Assert
        await Assert.That(advice?.Range).IsEqualTo(new TrimRange(2_500, 10_000));
    }

    [Test]
    public async Task Suggest_ShortInactiveStart_IsNotWorthACut()
    {
        // Arrange
        var scan = new ActivityScan([Span(0, 1_400)], [], [Span(0, 1_400)]);

        // Act
        var advice = TrimAdvisor.Suggest(Clip(10_000), scan);

        // Assert
        await Assert.That(advice).IsNull();
    }

    [Test]
    public async Task Suggest_StretchNotAtAnEdge_IsLeftAlone()
    {
        // Arrange
        var scan = new ActivityScan([Span(3_000, 7_000)], [], [Span(3_000, 7_000)]);

        // Act
        var advice = TrimAdvisor.Suggest(Clip(10_000), scan);

        // Assert
        await Assert.That(advice).IsNull();
    }

    [Test]
    public async Task Suggest_InactiveAlmostThroughout_LeavesTheClipAlone()
    {
        // Arrange
        var scan = new ActivityScan([Span(0, 4_800)], [], [Span(0, 4_800)]);

        // Act
        var advice = TrimAdvisor.Suggest(Clip(5_000), scan);

        // Assert
        await Assert.That(advice).IsNull();
    }

    [Test]
    public async Task Suggest_SignalsCoveringLessThanHalf_AreNotNamed()
    {
        // Arrange
        var scan = new ActivityScan([Span(0, 1_000)], [Span(800, 4_000)], [Span(0, 4_000)]);

        // Act
        var advice = TrimAdvisor.Suggest(Clip(10_000), scan);

        // Assert
        await Assert.That(advice?.Reason).IsEqualTo("Inactive for the first 4.0 s (frozen, silent).");
    }
}
