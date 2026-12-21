using System.Diagnostics;
using System.Text.Json;
using BangerClips.Core;
using BangerClips.Core.Agents;
using BangerClips.Core.Jobs;
using BangerClips.Desktop.Bridge;
using BangerClips.Desktop.Ffmpeg;
using BangerClips.Desktop.Files;
using BangerClips.Desktop.Tests.Support;
using BangerClips.Desktop.Updates;
using TUnit.Assertions.Enums;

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
    public async Task UpdateStatusReachesThePageAndRestartWaitsForTheRunningExport(CancellationToken cancellationToken)
    {
        var shell = new FakeShell();
        var grants = new FileGrants();
        using var exports = new ExportStore();
        using var runner = new NativeJobRunner(FfmpegTools.Bundled, grants, exports);
        var settingsFolder = Directory.CreateTempSubdirectory("bangerclips-settings-");
        var updater = new FakeUpdater { Release = new AvailableUpdate("1.1.0", "Notes", IsDelta: true) };
        BridgeHost? bridge = null;
        var updates = new UpdateCoordinator(
            updater, UpdateSettings.Load(Path.Combine(settingsFolder.FullName, "settings.json")), () => bridge!.JobRunning);
        bridge = new BridgeHost(shell, AppOrigin, grants, exports, runner, updates);
        try
        {
            await bridge.HandleAsync(Request(1, "getUpdateStatus", new { }), AppOrigin);
            await Assert.That(shell.ResponseTo(1).GetProperty("result").GetProperty("state").GetString()).IsEqualTo("idle");

            await bridge.HandleAsync(Request(2, "checkForUpdates", new { }), AppOrigin);
            while (updates.Status.State != UpdateState.Ready)
            {
                await Task.Delay(10, cancellationToken);
            }

            var pushed = shell.Sent.Last(message => message.GetProperty("kind").GetString() == "updateStatus")
                .GetProperty("result");
            await Assert.That(pushed.GetProperty("state").GetString()).IsEqualTo("ready");
            await Assert.That(pushed.GetProperty("update").GetProperty("version").GetString()).IsEqualTo("1.1.0");
            await Assert.That(pushed.GetProperty("update").GetProperty("isDelta").GetBoolean()).IsTrue();

            var endless = new FfmpegJob(FfmpegTool.Ffmpeg,
            [
                JobArgument.Literal("-re"), JobArgument.Literal("-stream_loop"), JobArgument.Literal("-1"),
                JobArgument.Literal("-i"), JobArgument.Input(),
                JobArgument.Literal("-f"), JobArgument.Literal("null"), JobArgument.FileOutput("discard.null")
            ]);
            var job = JsonDocument.Parse(JobJson(endless)).RootElement;
            var running = bridge.HandleAsync(
                Request(3, "runJob", new { job, inputFileId = grants.Grant(Fixtures.Sample).Id }), AppOrigin);
            await shell.WaitForProgressAsync(cancellationToken);

            await bridge.HandleAsync(Request(4, "restartToUpdate", new { }), AppOrigin);
            var refused = shell.ResponseTo(4);
            await Assert.That(refused.GetProperty("ok").GetBoolean()).IsFalse();
            await Assert.That(refused.GetProperty("error").GetString()).StartsWith("An export is running.");
            await Assert.That(updater.Restarted).IsNull();

            await bridge.HandleAsync(Request(5, "cancelJob", new { }), AppOrigin);
            await running.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            await bridge.HandleAsync(Request(6, "restartToUpdate", new { }), AppOrigin);
            await Assert.That(shell.ResponseTo(6).GetProperty("ok").GetBoolean()).IsTrue();
            await Assert.That(updater.Restarted?.Version).IsEqualTo("1.1.0");

            await bridge.HandleAsync(Request(7, "setUpdateChecks", new { enabled = false }), AppOrigin);
            await Assert.That(shell.ResponseTo(7).GetProperty("result").GetProperty("checksEnabled").GetBoolean()).IsFalse();
        }
        finally
        {
            settingsFolder.Delete(recursive: true);
        }
    }

    [Test]
    public async Task UpdateRequestsFailWhenTheAppDoesNotUpdateItself()
    {
        var shell = new FakeShell();
        var grants = new FileGrants();
        using var exports = new ExportStore();
        using var runner = new NativeJobRunner(FfmpegTools.Bundled, grants, exports);
        var bridge = new BridgeHost(shell, AppOrigin, grants, exports, runner);

        await bridge.HandleAsync(Request(1, "checkForUpdates", new { }), AppOrigin);

        await Assert.That(shell.ResponseTo(1).GetProperty("error").GetString())
            .IsEqualTo("This copy of BangerClips doesn't update itself.");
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

    [Test]
    public async Task FolderScanSkipsLinksAndSavesKeepTheLayoutWithoutReplacingFiles()
    {
        var shell = new FakeShell();
        var grants = new FileGrants();
        using var exports = new ExportStore();
        using var runner = new NativeJobRunner(FfmpegTools.Bundled, grants, exports);
        var bridge = new BridgeHost(shell, AppOrigin, grants, exports, runner);
        var work = Directory.CreateTempSubdirectory("bangerclips-folder-");
        try
        {
            var source = Directory.CreateDirectory(Path.Combine(work.FullName, "Clips"));
            CopyDirectory(Fixtures.Clips, source.FullName);
            var outside = Directory.CreateDirectory(Path.Combine(work.FullName, "Outside"));
            File.Copy(Fixtures.Sample, Path.Combine(outside.FullName, "elsewhere.mp4"));
            await CreateJunctionAsync(Path.Combine(source.FullName, "Linked"), outside.FullName);

            shell.FolderPaths.Enqueue(source.FullName);
            await bridge.HandleAsync(Request(1, "openFolder", new { }), AppOrigin);
            var folder = shell.ResponseTo(1).GetProperty("result");
            await Assert.That(folder.GetProperty("root").GetString()).IsEqualTo("Clips");
            var files = folder.GetProperty("files").EnumerateArray().ToList();
            await Assert.That(files.Select(file => file.GetProperty("relativePath").GetString() ?? string.Empty))
                .IsEquivalentTo(["Clips/intro.mp4", "Clips/Session 2/broken.mp4", "Clips/Session 2/outro.mp4", "Clips/steady.mp4"], CollectionOrdering.Matching);

            var outro = files[2];
            var outroId = outro.GetProperty("id").GetString()!;
            await bridge.HandleAsync(Request(2, "fileState", new { id = outroId }), AppOrigin);
            var state = shell.ResponseTo(2).GetProperty("result");
            await Assert.That(state.GetProperty("size").GetInt64()).IsEqualTo(outro.GetProperty("size").GetInt64());
            await Assert.That(state.GetProperty("lastModified").GetInt64()).IsEqualTo(outro.GetProperty("lastModified").GetInt64());

            var job = JsonDocument.Parse(JobJson(FfmpegJobs.StreamCopyTrim(new TrimRange(0, 3_500), "export.mp4"))).RootElement;
            await bridge.HandleAsync(Request(3, "runJob", new { job, inputFileId = outroId }), AppOrigin);
            await Assert.That(shell.ResponseTo(3).ToString()).Contains("\"completed\"");
            var exportId = shell.ResponseTo(3).GetProperty("result").GetProperty("result").GetProperty("files")[0].GetProperty("id").GetString();

            await bridge.HandleAsync(Request(4, "saveOutputTo", new { id = exportId, relativePath = "Clips/Session 2/outro (trimmed).mp4" }), AppOrigin);
            await Assert.That(shell.ResponseTo(4).GetProperty("error").GetString()).Contains("destination folder first");

            var destination = Directory.CreateDirectory(Path.Combine(work.FullName, "Trimmed"));
            shell.FolderPaths.Enqueue(destination.FullName);
            await bridge.HandleAsync(Request(5, "pickDestination", new { }), AppOrigin);
            await Assert.That(shell.ResponseTo(5).GetProperty("result").GetProperty("name").GetString()).IsEqualTo("Trimmed");

            await bridge.HandleAsync(Request(6, "saveOutputTo", new { id = exportId, relativePath = "Clips/Session 2/outro (trimmed).mp4" }), AppOrigin);
            await Assert.That(shell.ResponseTo(6).GetProperty("ok").GetBoolean()).IsTrue();
            var saved = Path.Combine(destination.FullName, "Clips", "Session 2", "outro (trimmed).mp4");
            await Assert.That(File.Exists(saved)).IsTrue();

            await File.WriteAllTextAsync(Path.Combine(destination.FullName, "taken.mp4"), "the user's file");
            await bridge.HandleAsync(Request(7, "saveOutputTo", new { id = exportId, relativePath = "taken.mp4" }), AppOrigin);
            await Assert.That(shell.ResponseTo(7).GetProperty("error").GetString()).Contains("already exists");
            await Assert.That(await File.ReadAllTextAsync(Path.Combine(destination.FullName, "taken.mp4"))).IsEqualTo("the user's file");

            foreach (var (id, path) in new[] { (8, "../escaped.mp4"), (9, "Clips/../../escaped.mp4"), (10, "C:/escaped.mp4"), (11, "Clips\\escaped.mp4") })
            {
                await bridge.HandleAsync(Request(id, "saveOutputTo", new { id = exportId, relativePath = path }), AppOrigin);
                await Assert.That(shell.ResponseTo(id).GetProperty("ok").GetBoolean()).IsFalse();
            }

            await Assert.That(Directory.GetFiles(work.FullName, "escaped.mp4", SearchOption.AllDirectories)).IsEmpty();

            File.Delete(Path.Combine(source.FullName, "Session 2", "outro.mp4"));
            await bridge.HandleAsync(Request(12, "fileState", new { id = outroId }), AppOrigin);
            await Assert.That(shell.ResponseTo(12).GetProperty("result").ValueKind).IsEqualTo(JsonValueKind.Null);

            await bridge.HandleAsync(Request(13, "openFolder", new { }), AppOrigin);
            await Assert.That(shell.ResponseTo(13).GetProperty("result").ValueKind).IsEqualTo(JsonValueKind.Null);
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    [Test]
    public async Task AgentCallsReachThePageOnlyWhileAccessIsOn(CancellationToken cancellationToken)
    {
        var shell = new FakeShell();
        var grants = new FileGrants();
        using var exports = new ExportStore();
        using var runner = new NativeJobRunner(FfmpegTools.Bundled, grants, exports);
        var bridge = new BridgeHost(shell, AppOrigin, grants, exports, runner);
        using var arguments = JsonDocument.Parse("""{"clipId":"4b7e2f1a-9c3d-4e5f-8a6b-1c2d3e4f5a6b"}""");
        var request = new AgentPipeRequest(AgentTools.GetTrimSuggestion, arguments.RootElement);

        var refused = await bridge.CallEditorAsync(request, cancellationToken);
        await Assert.That(refused).IsEqualTo(AgentToolResult.Failure(AgentTools.AccessOff));
        await Assert.That(shell.Sent).IsEmpty();

        await bridge.HandleAsync(Request(1, "setAgentAccess", new { enabled = true }), AppOrigin);
        await Assert.That(bridge.AgentAccess).IsTrue();
        var calling = bridge.CallEditorAsync(request, cancellationToken);
        var call = await shell.WaitForMessageAsync("agentCall", cancellationToken);
        await Assert.That(call.GetProperty("tool").GetString()).IsEqualTo(AgentTools.GetTrimSuggestion);
        await Assert.That(call.GetProperty("arguments").GetProperty("clipId").GetString()).IsEqualTo("4b7e2f1a-9c3d-4e5f-8a6b-1c2d3e4f5a6b");

        // An answer for a call that isn't waiting is ignored, so a stale page can't answer a later call.
        await bridge.HandleAsync(Request(2, "agentResult", new { callId = 999, isError = false, text = "stale" }), AppOrigin);
        await bridge.HandleAsync(
            Request(3, "agentResult", new { callId = call.GetProperty("id").GetInt32(), isError = false, text = """{"summary":"none"}""" }), AppOrigin);
        await Assert.That(await calling).IsEqualTo(new AgentToolResult(false, """{"summary":"none"}"""));

        await bridge.HandleAsync(Request(4, "setAgentAccess", new { enabled = false }), AppOrigin);
        await Assert.That(await bridge.CallEditorAsync(request, cancellationToken)).IsEqualTo(AgentToolResult.Failure(AgentTools.AccessOff));
        await Assert.That(shell.Sent.Count(message => message.GetProperty("kind").GetString() == "agentCall")).IsEqualTo(1);
    }

    // A junction needs no elevation, unlike a symbolic link, and is followed just the same by naive enumeration.
    private static async Task CreateJunctionAsync(string link, string target)
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", link, target])
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        })!;
        await process.WaitForExitAsync();
        if (process.ExitCode != 0 || !Directory.Exists(Path.Combine(link, ".")))
        {
            throw new InvalidOperationException($"mklink /J failed with exit code {process.ExitCode}.");
        }
    }

    private static void CopyDirectory(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }
}
