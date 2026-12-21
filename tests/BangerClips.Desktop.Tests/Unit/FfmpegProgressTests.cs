using BangerClips.Desktop.Ffmpeg;
using BangerClips.Desktop.Tests.Support;

namespace BangerClips.Desktop.Tests.Unit;

[UnitTest]
public sealed class FfmpegProgressTests
{
    [Test]
    public async Task TryParseOutTime_OutTimeLine_ReturnsWrittenTime()
    {
        // Act
        var parsed = FfmpegProgress.TryParseOutTime("out_time_us=1500250", out var written);

        // Assert
        await Assert.That(parsed).IsTrue();
        await Assert.That(written).IsEqualTo(TimeSpan.FromMicroseconds(1_500_250));
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("out_time_us=N/A")]
    [Arguments("out_time_us=-5")]
    [Arguments("out_time=00:00:01.500000")]
    [Arguments("progress=continue")]
    public async Task TryParseOutTime_OtherLine_ReturnsFalse(string? line)
    {
        // Act
        var parsed = FfmpegProgress.TryParseOutTime(line, out var written);

        // Assert
        await Assert.That(parsed).IsFalse();
        await Assert.That(written).IsEqualTo(TimeSpan.Zero);
    }
}
