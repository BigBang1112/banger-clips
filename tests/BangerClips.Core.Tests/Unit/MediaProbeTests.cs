using BangerClips.Core.Media;
using BangerClips.Core.Tests.Support;

namespace BangerClips.Core.Tests.Unit;

[UnitTest]
public sealed class MediaProbeTests
{
    private const string SampleJson = """
        {
            "streams": [
                { "index": 0, "codec_name": "h264", "codec_type": "video", "width": 320, "height": 180 },
                { "index": 1, "codec_name": "aac", "codec_type": "audio", "sample_rate": "48000" }
            ],
            "format": { "format_name": "mov,mp4,m4a,3gp,3g2,mj2", "duration": "4.022000", "size": "123388" }
        }
        """;

    [Test]
    public async Task Parse_FfprobeJson_ReadsFormatDurationSizeAndStreams()
    {
        // Act
        var probe = MediaProbe.Parse(SampleJson);

        // Assert
        await Assert.That(probe.FormatName).IsEqualTo("mov,mp4,m4a,3gp,3g2,mj2");
        await Assert.That(probe.DurationMilliseconds).IsEqualTo(4_022);
        await Assert.That(probe.SizeBytes).IsEqualTo(123_388);
        await Assert.That(probe.HasVideo).IsTrue();
        await Assert.That(probe.HasAudio).IsTrue();
        await Assert.That(probe.Streams).IsEquivalentTo(
        [
            new MediaStreamInfo(0, "video", "h264", 320, 180),
            new MediaStreamInfo(1, "audio", "aac", null, null)
        ]);
    }

    [Test]
    public async Task Parse_MissingOptionalFields_UsesFallbacks()
    {
        // Arrange
        const string json = """{ "streams": [ { "codec_type": "data" }, {} ], "format": { "duration": "1.5" } }""";

        // Act
        var probe = MediaProbe.Parse(json);

        // Assert
        await Assert.That(probe.FormatName).IsEqualTo("unknown");
        await Assert.That(probe.SizeBytes).IsNull();
        await Assert.That(probe.DurationMilliseconds).IsEqualTo(1_500);
        await Assert.That(probe.HasVideo).IsFalse();
        await Assert.That(probe.HasAudio).IsFalse();
        await Assert.That(probe.Streams).IsEquivalentTo(
        [
            new MediaStreamInfo(0, "data", null, null, null),
            new MediaStreamInfo(1, "unknown", null, null, null)
        ]);
    }

    [Test]
    [Arguments("not json")]
    [Arguments("[]")]
    [Arguments("""{ "streams": [] }""")]
    [Arguments("""{ "format": { "duration": "N/A" } }""")]
    [Arguments("""{ "format": { "duration": "-1" } }""")]
    public async Task Parse_UnusableOutput_ThrowsInvalidDataException(string json)
    {
        // Act & Assert
        await Assert.That(() => MediaProbe.Parse(json)).Throws<InvalidDataException>();
    }
}
