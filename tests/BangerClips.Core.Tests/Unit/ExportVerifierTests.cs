using BangerClips.Core.Exports;
using BangerClips.Core.Media;
using BangerClips.Core.Tests.Support;

namespace BangerClips.Core.Tests.Unit;

[UnitTest]
public sealed class ExportVerifierTests
{
    private static readonly MediaStreamInfo Video = new(0, "video", "h264", 320, 180, 30);
    private static readonly MediaStreamInfo Audio = new(1, "audio", "aac", null, null);
    private static readonly MediaProbe Source = new("mov,mp4,m4a,3gp,3g2,mj2", 4_000, 120_000, [Video, Audio]);

    private static ExportPlan Plan(ExportMethod method, long? limit = null) => new(
        new ExportRequest("source-id", "clip.mp4", Source, new TrimRange(1_500, 3_000), CutMode.StreamCopy, limit),
        new TrimRange(1_000, 3_000),
        method,
        null,
        []);

    private static MediaProbe Export(long durationMilliseconds, params MediaStreamInfo[] streams) =>
        new("mov,mp4,m4a,3gp,3g2,mj2", durationMilliseconds, null, streams.Length > 0 ? streams : [Video, Audio]);

    [Test]
    [Arguments(ExportMethod.StreamCopy, 2_149L)]
    [Arguments(ExportMethod.StreamCopy, 2_250L)]
    [Arguments(ExportMethod.EncodeToFit, 1_934L)]
    [Arguments(ExportMethod.Encode, 2_000L)]
    public async Task Check_ExportAsPlanned_FindsNoProblems(ExportMethod method, long duration)
    {
        // Act
        var problems = ExportVerifier.Check(Plan(method), method, Export(duration), 50_000);

        // Assert
        await Assert.That(problems).IsEmpty();
    }

    [Test]
    [Arguments(ExportMethod.StreamCopy, 1_800L)]
    [Arguments(ExportMethod.StreamCopy, 2_500L)]
    [Arguments(ExportMethod.Encode, 2_200L)]
    public async Task Check_DurationOutsideTheRange_ReportsIt(ExportMethod method, long duration)
    {
        // Act
        var problems = ExportVerifier.Check(Plan(method), method, Export(duration), 50_000);

        // Assert
        await Assert.That(problems.Single()).Contains("but the kept range lasts 0:02.000");
    }

    [Test]
    public async Task Check_MissingOrChangedStreams_ReportsEach()
    {
        // Act
        var noAudio = ExportVerifier.Check(Plan(ExportMethod.Encode), ExportMethod.Encode, Export(2_000, Video), 50_000);
        var noVideo = ExportVerifier.Check(Plan(ExportMethod.Encode), ExportMethod.Encode, Export(2_000, Audio), 50_000);
        var resized = ExportVerifier.Check(Plan(ExportMethod.Encode), ExportMethod.Encode, Export(2_000, Video with { Width = 640 }, Audio), 50_000);
        var recoded = ExportVerifier.Check(
            Plan(ExportMethod.StreamCopy),
            ExportMethod.StreamCopy,
            Export(2_000, Video with { CodecName = "hevc" }, Audio with { CodecName = "opus" }),
            50_000);

        // Assert
        await Assert.That(noAudio.Single()).IsEqualTo("The export has 0 audio tracks instead of 1.");
        await Assert.That(noVideo.Single()).IsEqualTo("The export has 0 video tracks instead of 1.");
        await Assert.That(resized.Single()).IsEqualTo("The video is 640×180 instead of 320×180.");
        await Assert.That(recoded).IsEquivalentTo(
        [
            "The video was changed although it was meant to be copied.",
            "The audio was changed although it was meant to be copied."
        ]);
    }

    [Test]
    public async Task Check_ReencodedCodecs_AreExpected()
    {
        // Act
        var problems = ExportVerifier.Check(Plan(ExportMethod.Encode), ExportMethod.Encode, Export(2_000, Video, Audio with { CodecName = "opus" }), 50_000);

        // Assert
        await Assert.That(problems).IsEmpty();
    }

    [Test]
    public async Task Check_OverTheLimitByOneByte_ReportsIt()
    {
        // Act
        var atLimit = ExportVerifier.Check(Plan(ExportMethod.EncodeToFit, 50_000), ExportMethod.EncodeToFit, Export(2_000), 50_000);
        var overLimit = ExportVerifier.Check(Plan(ExportMethod.EncodeToFit, 50_000), ExportMethod.EncodeToFit, Export(2_000), 50_001);

        // Assert
        await Assert.That(atLimit).IsEmpty();
        await Assert.That(overLimit.Single()).IsEqualTo("The export is 50,001 bytes, over the 50,000-byte limit.");
    }
}
