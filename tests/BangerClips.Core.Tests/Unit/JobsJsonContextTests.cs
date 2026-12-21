using System.Text.Json;
using BangerClips.Core.Jobs;
using BangerClips.Core.Tests.Support;

namespace BangerClips.Core.Tests.Unit;

[UnitTest]
public sealed class JobsJsonContextTests
{
    [Test]
    public async Task Serialize_FfmpegJob_UsesShapeTheBrowserRunnerValidates()
    {
        // Arrange
        var job = new FfmpegJob(FfmpegTool.Ffprobe, [JobArgument.Literal("-v"), JobArgument.Input(), JobArgument.TextOutput("probe.json")]);

        // Act
        var json = JsonSerializer.Serialize(job, JobsJsonContext.Default.FfmpegJob);

        // Assert
        await Assert.That(json).IsEqualTo(
            """{"tool":"Ffprobe","arguments":[{"kind":"Literal","value":"-v"},{"kind":"Input","value":""},{"kind":"TextOutput","value":"probe.json"}],"keepsFullLog":false}""");
    }

    [Test]
    public async Task Deserialize_RunnerResult_ReadsOutputsAndFiles()
    {
        // Arrange
        const string json = """
            {
                "exitCode": 0,
                "textOutputs": { "probe.json": "{}" },
                "files": [ { "name": "export.mp4", "id": "a1", "bytes": 2048 } ],
                "log": "done"
            }
            """;

        // Act
        var result = JsonSerializer.Deserialize(json, JobsJsonContext.Default.JobResult);

        // Assert
        await Assert.That(result).IsNotNull();
        await Assert.That(result!.Succeeded).IsTrue();
        await Assert.That(result.TextOutputs["probe.json"]).IsEqualTo("{}");
        await Assert.That(result.Files).IsEquivalentTo([new JobOutputFile("export.mp4", "a1", 2048)]);
        await Assert.That(result.Log).IsEqualTo("done");
    }

    [Test]
    public async Task Serialize_DetectionJob_TellsTheRunnerToKeepTheWholeLog()
    {
        // Arrange
        var job = FfmpegJobs.DetectInactivity(new TrimRange(0, 1_000), hasVideo: true, hasAudio: false, threads: null);

        // Act
        var json = JsonSerializer.Serialize(job, JobsJsonContext.Default.FfmpegJob);

        // Assert
        await Assert.That(json).EndsWith(""","keepsFullLog":true}""");
    }
}
