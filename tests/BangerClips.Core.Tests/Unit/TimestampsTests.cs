using BangerClips.Core.Tests.Support;

namespace BangerClips.Core.Tests.Unit;

[UnitTest]
public sealed class TimestampsTests
{
    [Test]
    [Arguments("75", 75_000L)]
    [Arguments("75.5", 75_500L)]
    [Arguments(" 1:15.25 ", 75_250L)]
    [Arguments("0:01:15.0005", 75_001L)]
    [Arguments("1:00:00", 3_600_000L)]
    [Arguments("0", 0L)]
    public async Task TryParse_SupportedFormats_ReturnsMilliseconds(string text, long expected)
    {
        // Act
        var parsed = Timestamps.TryParse(text, out var milliseconds);

        // Assert
        await Assert.That(parsed).IsTrue();
        await Assert.That(milliseconds).IsEqualTo(expected);
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("abc")]
    [Arguments("-5")]
    [Arguments("1:60")]
    [Arguments("1:60:00")]
    [Arguments("1:2:3:4")]
    [Arguments("1,5")]
    [Arguments(":30")]
    public async Task TryParse_InvalidText_ReturnsFalse(string? text)
    {
        // Act
        var parsed = Timestamps.TryParse(text, out var milliseconds);

        // Assert
        await Assert.That(parsed).IsFalse();
        await Assert.That(milliseconds).IsEqualTo(0);
    }

    [Test]
    [Arguments(0L, "0:00.000")]
    [Arguments(75_250L, "1:15.250")]
    [Arguments(3_723_004L, "1:02:03.004")]
    public async Task Format_Milliseconds_ReturnsReadableTime(long milliseconds, string expected)
    {
        // Act
        var text = Timestamps.Format(milliseconds);

        // Assert
        await Assert.That(text).IsEqualTo(expected);
        await Assert.That(Timestamps.TryParse(text, out var roundTripped)).IsTrue();
        await Assert.That(roundTripped).IsEqualTo(milliseconds);
    }

    [Test]
    [Arguments(0L, "0.000")]
    [Arguments(1_005L, "1.005")]
    [Arguments(3_723_004L, "3723.004")]
    public async Task ToSecondsArgument_Milliseconds_UsesInvariantSeconds(long milliseconds, string expected)
    {
        // Act
        var argument = Timestamps.ToSecondsArgument(milliseconds);

        // Assert
        await Assert.That(argument).IsEqualTo(expected);
    }

    [Test]
    public async Task Format_NegativeMilliseconds_ThrowsArgumentOutOfRangeException()
    {
        // Act & Assert
        await Assert.That(() => Timestamps.Format(-1)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => Timestamps.ToSecondsArgument(-1)).Throws<ArgumentOutOfRangeException>();
    }
}
