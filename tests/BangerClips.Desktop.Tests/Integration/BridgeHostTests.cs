using System.Text.Json;
using BangerClips.Core;
using BangerClips.Core.Jobs;
using BangerClips.Desktop.Bridge;
using BangerClips.Desktop.Ffmpeg;
using BangerClips.Desktop.Files;
using BangerClips.Desktop.Tests.Support;

namespace BangerClips.Desktop.Tests.Integration;

[IntegrationTest]
public sealed class BridgeHostTests
{
    private static readonly Uri AppOrigin = new("http://127.0.0.1:5000/");

    private static string Request(int id, string type, object payload) =>
        JsonSerializer.Serialize(new { id, type, payload }, JsonSerializerOptions.Web);

    private static string JobJson(FfmpegJob job) => JsonSerializer.Serialize(job, JobsJsonContext.Default.FfmpegJob);

    [Test]
    public async Task OpenTrimAndSaveWithoutReplacingFiles()
    {
        var shell = new FakeShell { OpenPath = Fixtures.Sample };
        var grants = new FileGrants();
        using var exports = new ExportStore();
        using var runner = new NativeJobRunner(FfmpegTools.Bundled, grants, exports);
        var bridge = new BridgeHost(shell, AppOrigin, grants, exports, runner);
        var saveDirectory = Directory.CreateTempSubdirectory("bangerclips-save-");
        try
        {
            await bridge.HandleAsync(Request(1, "openFile", new { }), new Uri(AppOrigin, "/index.html"));
            var opened = shell.ResponseTo(1).GetProperty("result");
            await Assert.That(opened.GetProperty("name").GetString()).IsEqualTo("sample.mp4");

            var job = JsonDocument.Parse(JobJson(FfmpegJobs.StreamCopyTrim(new TrimRange(1_000, 3_000), "export.mp4"))).RootElement;
            await bridge.HandleAsync(
                Request(2, "runJob", new { job, inputFileId = opened.GetProperty("id").GetString() }), AppOrigin);
            var outcome = shell.ResponseTo(2).GetProperty("result");
            await Assert.That(outcome.GetProperty("status").GetString()).IsEqualTo("completed");
            var export = outcome.GetProperty("result").GetProperty("files")[0];
            var exportId = export.GetProperty("id").GetString();

            shell.SavePath = Path.Combine(saveDirectory.FullName, "sample (trimmed).mp4");
            await bridge.HandleAsync(Request(3, "saveOutput", new { id = exportId, fileName = "sample (trimmed).mp4" }), AppOrigin);
            await Assert.That(shell.ResponseTo(3).GetProperty("result").GetProperty("saved").GetBoolean()).IsTrue();
            await Assert.That(shell.LastSuggestedName).IsEqualTo("sample (trimmed).mp4");
            await Assert.That(new FileInfo(shell.SavePath).Length).IsEqualTo(export.GetProperty("bytes").GetInt64());

            await bridge.HandleAsync(Request(4, "saveOutput", new { id = exportId, fileName = "sample (trimmed).mp4" }), AppOrigin);
            var refused = shell.ResponseTo(4);
            await Assert.That(refused.GetProperty("ok").GetBoolean()).IsFalse();
            await Assert.That(refused.GetProperty("error").GetString()).Contains("already exists");

            shell.SavePath = null;
            await bridge.HandleAsync(Request(5, "saveOutput", new { id = exportId }), AppOrigin);
            await Assert.That(shell.ResponseTo(5).GetProperty("result").GetProperty("saved").GetBoolean()).IsFalse();

            await bridge.HandleAsync(Request(6, "releaseOutput", new { id = exportId }), AppOrigin);
            await Assert.That(exports.TryGet(exportId!, out _)).IsFalse();
        }
        finally
        {
            saveDirectory.Delete(recursive: true);
        }
    }

    [Test]
    public async Task CancelJobEndsTheRunningJob(CancellationToken cancellationToken)
    {
        var shell = new FakeShell();
        var grants = new FileGrants();
        using var exports = new ExportStore();
        using var runner = new NativeJobRunner(FfmpegTools.Bundled, grants, exports);
        var bridge = new BridgeHost(shell, AppOrigin, grants, exports, runner);
        var endless = new FfmpegJob(FfmpegTool.Ffmpeg,
        [
            JobArgument.Literal("-re"), JobArgument.Literal("-stream_loop"), JobArgument.Literal("-1"),
            JobArgument.Literal("-i"), JobArgument.Input(),
            JobArgument.Literal("-f"), JobArgument.Literal("null"), JobArgument.FileOutput("discard.null")
        ]);
        var job = JsonDocument.Parse(JobJson(endless)).RootElement;

        var running = bridge.HandleAsync(
            Request(1, "runJob", new { job, inputFileId = grants.Grant(Fixtures.Sample).Id }), AppOrigin);
        await shell.WaitForProgressAsync(cancellationToken);
        await bridge.HandleAsync(Request(2, "cancelJob", new { }), AppOrigin);
        await running.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);

        await Assert.That(shell.ResponseTo(1).GetProperty("result").GetProperty("status").GetString()).IsEqualTo("cancelled");
        await Assert.That(shell.ResponseTo(2).GetProperty("ok").GetBoolean()).IsTrue();
    }

    [Test]
    public async Task OtherOriginsAndMalformedMessagesAreIgnoredAndUnknownRequestsFail()
    {
        var shell = new FakeShell { OpenPath = Fixtures.Sample };
        var grants = new FileGrants();
        using var exports = new ExportStore();
        using var runner = new NativeJobRunner(FfmpegTools.Bundled, grants, exports);
        var bridge = new BridgeHost(shell, AppOrigin, grants, exports, runner);

        await bridge.HandleAsync(Request(1, "openFile", new { }), new Uri("http://127.0.0.1:5001/"));
        await bridge.HandleAsync(Request(2, "openFile", new { }), new Uri("https://example.com/"));
        await bridge.HandleAsync(Request(3, "openFile", new { }), null);
        await bridge.HandleAsync("not json", AppOrigin);
        await Assert.That(shell.Sent).IsEmpty();

        await bridge.HandleAsync(Request(4, "deleteEverything", new { }), AppOrigin);
        var reply = shell.ResponseTo(4);
        await Assert.That(reply.GetProperty("ok").GetBoolean()).IsFalse();
        await Assert.That(reply.GetProperty("error").GetString()).Contains("deleteEverything");
    }
}
