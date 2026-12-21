namespace BangerClips.Core.Tests;

public class TrimRangeTests
{
    [Test]
    public async Task RangeCanEndAtClipDuration()
    {
        var range = new TrimRange(200, 500);

        await Assert.That(range.DurationMilliseconds).IsEqualTo(300);
        await Assert.That(range.FitsWithin(500)).IsTrue();
        await Assert.That(range.FitsWithin(499)).IsFalse();
    }

    [Test]
    [Arguments(-1, 200)]
    [Arguments(200, 200)]
    [Arguments(200, 100)]
    public async Task InvalidBoundsAreRejected(int start, int end)
    {
        await Assert.That(() => new TrimRange(start, end)).Throws<ArgumentOutOfRangeException>();
    }
}
