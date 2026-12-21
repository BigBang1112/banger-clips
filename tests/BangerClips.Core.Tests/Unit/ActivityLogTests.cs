using BangerClips.Core.Media;
using BangerClips.Core.Tests.Support;

namespace BangerClips.Core.Tests.Unit;

[UnitTest]
public sealed class ActivityLogTests
{
    [Test]
    public async Task Parse_DetectorLines_ReadsEachKindOfStretch()
    {
        // Arrange
        const string log = """
            [blackdetect @ 0x5f2c] black_start:0 black_end:2.5 black_duration:2.5
            [freezedetect @ 0x5f2d] lavfi.freezedetect.freeze_start: 0
            [freezedetect @ 0x5f2d] lavfi.freezedetect.freeze_duration: 2.5
            [freezedetect @ 0x5f2d] lavfi.freezedetect.freeze_end: 2.5
            [silencedetect @ 0x5f2e] silence_start: 0
            [silencedetect @ 0x5f2e] silence_end: 2.50004 | silence_duration: 2.50004
            """;

        // Act
        var scan = ActivityLog.Parse(log, new TrimRange(0, 5_500));

        // Assert
        await Assert.That(scan.Black).IsEquivalentTo([new MediaInterval(0, 2_500)]);
        await Assert.That(scan.Frozen).IsEquivalentTo([new MediaInterval(0, 2_500)]);
        await Assert.That(scan.Silent).IsEquivalentTo([new MediaInterval(0, 2_500)]);
    }

    [Test]
    public async Task Parse_StretchesStillOpenAtTheEnd_CloseThemAtTheWindowEnd()
    {
        // Arrange
        const string log = """
            [freezedetect @ 0x1] lavfi.freezedetect.freeze_start: 3
            [silencedetect @ 0x2] silence_start: 3.00002
            """;

        // Act
        var scan = ActivityLog.Parse(log, new TrimRange(0, 6_000));

        // Assert
        await Assert.That(scan.Frozen).IsEquivalentTo([new MediaInterval(3_000, 6_000)]);
        await Assert.That(scan.Silent).IsEquivalentTo([new MediaInterval(3_000, 6_000)]);
    }

    [Test]
    public async Task Parse_LaterWindow_OffsetsTimesAndClampsThemToTheWindow()
    {
        // Arrange
        const string log = """
            [blackdetect @ 0x1] black_start:-0.02 black_end:1.5 black_duration:1.52
            [silencedetect @ 0x2] silence_start: 18
            [silencedetect @ 0x2] silence_end: 21.3 | silence_duration: 3.3
            """;

        // Act
        var scan = ActivityLog.Parse(log, new TrimRange(40_000, 60_000));

        // Assert
        await Assert.That(scan.Black).IsEquivalentTo([new MediaInterval(40_000, 41_500)]);
        await Assert.That(scan.Silent).IsEquivalentTo([new MediaInterval(58_000, 60_000)]);
    }

    [Test]
    public async Task Parse_ExponentTimes_ReadsThemAsNumbers()
    {
        // Arrange
        const string log = """
            [silencedetect @ 0x2] silence_start: 1e-05
            [silencedetect @ 0x2] silence_end: 2.1 | silence_duration: 2.09999
            """;

        // Act
        var scan = ActivityLog.Parse(log, new TrimRange(0, 4_000));

        // Assert
        await Assert.That(scan.Silent).IsEquivalentTo([new MediaInterval(0, 2_100)]);
    }

    [Test]
    public async Task Parse_EndWithoutStartAndEmptyStretches_AreIgnored()
    {
        // Arrange
        const string log = """
            frame=  165 fps=0.0 q=-0.0 Lsize=N/A time=00:00:05.50
            [freezedetect @ 0x1] lavfi.freezedetect.freeze_end: 2
            [blackdetect @ 0x2] black_start:1 black_end:1 black_duration:0
            Aborted()
            """;

        // Act
        var scan = ActivityLog.Parse(log, new TrimRange(0, 4_000));

        // Assert
        await Assert.That(scan).IsEquivalentTo(ActivityScan.Empty);
    }

    [Test]
    public async Task Combine_TwoWindows_KeepsTheStretchesOfBoth()
    {
        // Arrange
        var first = new ActivityScan([new MediaInterval(0, 1_000)], [], []);
        var second = new ActivityScan([new MediaInterval(50_000, 60_000)], [], [new MediaInterval(55_000, 60_000)]);

        // Act
        var combined = first.Combine(second);

        // Assert
        await Assert.That(combined.Black).IsEquivalentTo([new MediaInterval(0, 1_000), new MediaInterval(50_000, 60_000)]);
        await Assert.That(combined.Frozen).IsEmpty();
        await Assert.That(combined.Silent).IsEquivalentTo([new MediaInterval(55_000, 60_000)]);
    }
}
