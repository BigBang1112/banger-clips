using BangerClips.Core.Media;
using BangerClips.Core.Tests.Support;

namespace BangerClips.Core.Tests.Unit;

[UnitTest]
public sealed class KeyframeProbeTests
{
    [Test]
    public async Task LastAtOrBefore_PacketsInDecodeOrder_ReturnsTheLatestEarlierKeyframe()
    {
        // Arrange
        var json = ProbeJson.Packets((1m, true), (1.133333m, false), (1.066667m, false), (2m, true), (1.9m, false));

        // Act
        var keyframe = KeyframeProbe.LastAtOrBefore(json, 1.5m);

        // Assert
        await Assert.That(keyframe).IsEqualTo(1m);
    }

    [Test]
    public async Task LastAtOrBefore_KeyframePrintedJustAfterTheStart_CountsItAsAtTheStart()
    {
        // Act
        var keyframe = KeyframeProbe.LastAtOrBefore(ProbeJson.Packets((0m, true), (2.000001m, true)), 2m);

        // Assert
        await Assert.That(keyframe).IsEqualTo(2.000001m);
    }

    [Test]
    [Arguments("{}")]
    [Arguments("""{ "packets": [] }""")]
    [Arguments("""{ "packets": [ { "pts_time": "3.000000", "flags": "K__" }, { "pts_time": "0.500000", "flags": "___" } ] }""")]
    [Arguments("""{ "packets": [ { "pts_time": "N/A", "flags": "K__" }, { "flags": "K__" }, 7 ] }""")]
    public async Task LastAtOrBefore_NoEarlierKeyframe_ReturnsNull(string json)
    {
        // Act
        var keyframe = KeyframeProbe.LastAtOrBefore(json, 2m);

        // Assert
        await Assert.That(keyframe).IsNull();
    }

    [Test]
    [Arguments("not json")]
    [Arguments("[]")]
    [Arguments("""{ "packets": {} }""")]
    public async Task LastAtOrBefore_NotAPacketList_ThrowsInvalidDataException(string json)
    {
        // Act & Assert
        await Assert.That(() => KeyframeProbe.LastAtOrBefore(json, 2m)).Throws<InvalidDataException>();
    }
}
