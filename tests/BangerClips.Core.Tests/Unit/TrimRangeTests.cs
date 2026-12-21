using BangerClips.Core.Tests.Support;

namespace BangerClips.Core.Tests.Unit;

[UnitTest]
public sealed class TrimRangeTests
{
    [Test]
    public async Task FitsWithin_RangeEndsAtClipDuration_ReturnsExpectedResult()
    {
        // Arrange
        var range = new TrimRange(200, 500);

        // Act
        var fitsExact = range.FitsWithin(500);
        var fitsShorter = range.FitsWithin(499);

        // Assert
        await Assert.That(range.StartMilliseconds).IsEqualTo(200);
        await Assert.That(range.EndMilliseconds).IsEqualTo(500);
        await Assert.That(range.DurationMilliseconds).IsEqualTo(300);
        await Assert.That(fitsExact).IsTrue();
        await Assert.That(fitsShorter).IsFalse();
    }

    [Test]
    [Arguments(-1, 200)]
    [Arguments(200, 200)]
    [Arguments(200, 100)]
    public async Task Constructor_InvalidBounds_ThrowsArgumentOutOfRangeException(int start, int end)
    {
        // Act & Assert
        await Assert.That(() => new TrimRange(start, end)).Throws<ArgumentOutOfRangeException>();
    }
}
