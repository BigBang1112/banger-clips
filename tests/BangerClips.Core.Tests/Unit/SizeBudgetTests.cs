using BangerClips.Core.Exports;
using BangerClips.Core.Tests.Support;

namespace BangerClips.Core.Tests.Unit;

[UnitTest]
public sealed class SizeBudgetTests
{
    [Test]
    public async Task For_TenMegabytesForAMinute_ReservesOverheadAndAudio()
    {
        // Act
        var budget = SizeBudget.For(10_000_000, 60_000, audioStreams: 1, videoScale: 1);

        // Assert
        await Assert.That(budget!.AudioBitrate).IsEqualTo(128_000);
        var totalBits = (budget.VideoBitrate + budget.AudioBitrate) * 60;
        await Assert.That(totalBits / 8).IsBetween(9_700_000, 9_800_000);
    }

    [Test]
    [Arguments(100_000_000, 160_000)]
    [Arguments(3_000_000, 96_000)]
    [Arguments(1_200_000, 64_000)]
    [Arguments(600_000, 32_000)]
    public async Task For_TighterLimits_GiveLessToTheAudio(long maximumBytes, long audioBitrate)
    {
        // Act
        var budget = SizeBudget.For(maximumBytes, 60_000, audioStreams: 1, videoScale: 1);

        // Assert
        await Assert.That(budget!.AudioBitrate).IsEqualTo(audioBitrate);
    }

    [Test]
    public async Task For_NoAudio_GivesEverythingToTheVideo()
    {
        // Act
        var withAudio = SizeBudget.For(10_000_000, 60_000, audioStreams: 1, videoScale: 1)!;
        var withoutAudio = SizeBudget.For(10_000_000, 60_000, audioStreams: 0, videoScale: 1)!;

        // Assert
        await Assert.That(withoutAudio.AudioBitrate).IsEqualTo(0);
        await Assert.That(withoutAudio.VideoBitrate).IsEqualTo(withAudio.VideoBitrate + withAudio.AudioBitrate);
    }

    [Test]
    public async Task For_SmallerScale_LowersOnlyTheVideo()
    {
        // Act
        var full = SizeBudget.For(10_000_000, 60_000, audioStreams: 1, videoScale: 1)!;
        var scaled = SizeBudget.For(10_000_000, 60_000, audioStreams: 1, videoScale: 0.5)!;

        // Assert
        await Assert.That(scaled.AudioBitrate).IsEqualTo(full.AudioBitrate);
        await Assert.That(scaled.VideoBitrate).IsEqualTo(full.VideoBitrate / 2);
    }

    [Test]
    public async Task For_LimitBelowTheSmallestFittingSize_ReturnsNull()
    {
        // Arrange
        var smallest = SizeBudget.SmallestFittingBytes(60_000, audioStreams: 1);

        // Act
        var fits = SizeBudget.For(smallest, 60_000, audioStreams: 1, videoScale: 1);
        var tooSmall = SizeBudget.For(smallest - 2_000, 60_000, audioStreams: 1, videoScale: 1);

        // Assert
        await Assert.That(fits).IsNotNull();
        await Assert.That(tooSmall).IsNull();
    }

    [Test]
    public async Task For_InvalidArguments_ThrowArgumentOutOfRangeException()
    {
        // Act & Assert
        await Assert.That(() => SizeBudget.For(0, 1_000, 1, 1)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => SizeBudget.For(1_000, 0, 1, 1)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => SizeBudget.For(1_000, 1_000, -1, 1)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => SizeBudget.For(1_000, 1_000, 1, 0)).Throws<ArgumentOutOfRangeException>();
    }
}
