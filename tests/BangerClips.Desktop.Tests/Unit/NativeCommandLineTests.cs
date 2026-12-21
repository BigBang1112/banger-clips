using BangerClips.Core.Jobs;
using BangerClips.Core;
using BangerClips.Desktop.Ffmpeg;
using BangerClips.Desktop.Tests.Support;
using TUnit.Assertions.Enums;

namespace BangerClips.Desktop.Tests.Unit;

[UnitTest]
public sealed class NativeCommandLineTests
{
    private static readonly string Input = Path.GetFullPath(Path.Combine("clips", "run: 1.mp4"));
    private static readonly string Output = Path.GetFullPath("job");

    [Test]
    public async Task Build_StreamCopyTrim_AddsProgressAndRestrictsInputToFiles()
    {
        // Arrange
        var job = FfmpegJobs.StreamCopyTrim(new TrimRange(1_000, 3_000), "export.mp4");

        // Act
        var commandLine = NativeCommandLine.Build(job, Input, Output);

        // Assert
        await Assert.That(commandLine).IsEquivalentTo(
        [
            "-nostdin", "-nostats", "-progress", "pipe:1",
            "-hide_banner", "-ss", "1.000",
            "-protocol_whitelist", "file,pipe", "-i", "file:" + Input,
            "-t", "2.000", "-map", "0:v?", "-map", "0:a?", "-c", "copy", "-map_metadata", "0",
            "-avoid_negative_ts", "make_zero", "-movflags", "+faststart",
            "file:" + Path.Combine(Output, "export.mp4")
        ], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Build_Probe_RestrictsInputWithoutFfmpegOnlyOptions()
    {
        // Act
        var commandLine = NativeCommandLine.Build(FfmpegJobs.Probe(), Input, Output);

        // Assert
        await Assert.That(commandLine).IsEquivalentTo(
        [
            "-v", "error", "-print_format", "json", "-show_format", "-show_streams",
            "-protocol_whitelist", "file,pipe", "file:" + Input,
            "-o", "file:" + Path.Combine(Output, "probe.json")
        ], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("../escape.mp4")]
    [Arguments("..")]
    [Arguments(".hidden")]
    [Arguments("C:clip.mp4")]
    [Arguments("")]
    public async Task Build_OutputNameWithPathParts_ThrowsArgumentException(string outputName)
    {
        // Arrange
        var job = new FfmpegJob(FfmpegTool.Ffmpeg,
            [JobArgument.Literal("-i"), JobArgument.Input(), JobArgument.FileOutput(outputName)]);

        // Act & Assert
        await Assert.That(() => NativeCommandLine.Build(job, Input, Output)).Throws<ArgumentException>();
    }

    [Test]
    public async Task Build_FfmpegInputWithoutDashI_ThrowsArgumentException()
    {
        // Arrange
        var job = new FfmpegJob(FfmpegTool.Ffmpeg, [JobArgument.Input(), JobArgument.FileOutput("out.mp4")]);

        // Act & Assert
        await Assert.That(() => NativeCommandLine.Build(job, Input, Output)).Throws<ArgumentException>();
    }

    [Test]
    [Arguments(0)]
    [Arguments(2)]
    public async Task Build_InputCountOtherThanOne_ThrowsArgumentException(int inputs)
    {
        // Arrange
        var arguments = Enumerable.Range(0, inputs).SelectMany(_ => new[] { JobArgument.Literal("-i"), JobArgument.Input() });
        var job = new FfmpegJob(FfmpegTool.Ffmpeg, [.. arguments, JobArgument.FileOutput("out.mp4")]);

        // Act & Assert
        await Assert.That(() => NativeCommandLine.Build(job, Input, Output)).Throws<ArgumentException>();
    }
}
