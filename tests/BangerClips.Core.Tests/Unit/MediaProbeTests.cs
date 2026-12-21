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

    [Test]
    public async Task Parse_StartTimeFrameRateAndCoverArt_ReadsThem()
    {
        // Arrange
        const string json = """
            {
                "streams": [
                    { "index": 0, "codec_type": "video", "codec_name": "h264", "avg_frame_rate": "30000/1001" },
                    { "index": 1, "codec_type": "audio", "codec_name": "aac", "avg_frame_rate": "0/0" },
                    { "index": 2, "codec_type": "video", "codec_name": "mjpeg", "r_frame_rate": "90000/1", "disposition": { "attached_pic": 1 } }
                ],
                "format": { "duration": "2.0", "start_time": "-0.021333" }
            }
            """;

        // Act
        var probe = MediaProbe.Parse(json);

        // Assert
        await Assert.That(probe.StartSeconds).IsEqualTo(-0.021333m);
        await Assert.That(probe.Streams[0].FrameRate!.Value).IsEqualTo(30000 / 1001d).Within(1e-9);
        await Assert.That(probe.Streams[1].FrameRate).IsNull();
        await Assert.That(probe.Streams[2].IsAttachedPicture).IsTrue();
        await Assert.That(probe.MainVideo).IsEqualTo(probe.Streams[0]);
        await Assert.That(probe.VideoStreams.Count()).IsEqualTo(1);
        await Assert.That(probe.AudioStreams.Count()).IsEqualTo(1);
    }
}
