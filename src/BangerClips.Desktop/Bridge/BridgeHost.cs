using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using BangerClips.Core.Agents;
using BangerClips.Core.Jobs;
using BangerClips.Desktop.Files;
using BangerClips.Desktop.Updates;

namespace BangerClips.Desktop.Bridge;

/// <summary>
/// Answers the editor's requests. Only the editor's own origin is heard, and it can only name files by the IDs the
/// user granted through a native dialog; video bytes never pass through here.
/// </summary>
internal sealed class BridgeHost(
    IDesktopShell shell,
    Uri appOrigin,
    FileGrants grants,
    ExportStore exports,
    IFfmpegJobRunner runner,
    UpdateCoordinator? updates = null)
{
    private static readonly TimeSpan ProgressInterval = TimeSpan.FromMilliseconds(250);

    // A suggestion analyzes up to 40 s of footage, which takes a while on a slow device; a page that never answers,
    // because it was closed or reloaded mid-call, must not hold the agent forever.
    private static readonly TimeSpan AgentCallTimeout = TimeSpan.FromMinutes(5);
    private static readonly JsonElement Acknowledged = JsonSerializer.SerializeToElement(true, BridgeJsonContext.Default.Boolean);

    private readonly Lock sync = new();
    private int updatesWatched;
    private CancellationTokenSource? runningJob;
    private DestinationFolder? destination;
    private readonly ConcurrentDictionary<int, TaskCompletionSource<AgentToolResult>> agentCalls = new();
    private int nextAgentCall;
    private volatile bool agentAccess;

    /// <summary>Whether the user turned on agent access in the editor page.</summary>
    public bool AgentAccess => agentAccess;

    /// <summary>Whether an FFmpeg job, such as an export, is running.</summary>
    public bool JobRunning
    {
        get
        {
            lock (sync)
            {
                return runningJob is not null;
            }
        }
    }

    private JsonElement WatchUpdates()
    {
        // The startup check begins before the window exists, and sending to a WebView that isn't there yet blocks;
        // once the page has asked for the status, it is there to hear the changes.
        if (Interlocked.Exchange(ref updatesWatched, 1) == 0)
        {
            Updates.Changed += status => _ = SendAsync(BridgeMessage.Update(Serialize(status)));
        }

        return Serialize(Updates.Status);
    }

    /// <summary>
    /// Runs a tool call from the MCP companion in the editor page. The host refuses it while access is off; the page
    /// checks again, so a page that reloaded with access off refuses it too.
    /// </summary>
    public async Task<AgentToolResult> CallEditorAsync(AgentPipeRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!agentAccess)
        {
            return AgentToolResult.Failure(AgentTools.AccessOff);
        }

        var id = Interlocked.Increment(ref nextAgentCall);
        var answer = new TaskCompletionSource<AgentToolResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        agentCalls[id] = answer;
        try
        {
            await SendAsync(BridgeMessage.AgentCall(id, request.Tool, request.Arguments));
            return await answer.Task.WaitAsync(AgentCallTimeout, cancellationToken);
        }
        catch (TimeoutException)
        {
            return AgentToolResult.Failure("BangerClips didn't answer in time. The editor may have been closed or reloaded.");
        }
        finally
        {
            agentCalls.TryRemove(id, out _);
        }
    }

    public Task HandleAsync(string message, Uri? source)
    {
        if (source is null ||
            !string.Equals(source.GetLeftPart(UriPartial.Authority), appOrigin.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase))
        {
            return Task.CompletedTask;
        }

        BridgeRequest? request;
        try
        {
            request = JsonSerializer.Deserialize(message, BridgeJsonContext.Default.BridgeRequest);
        }
        catch (JsonException)
        {
            return Task.CompletedTask;
        }

        return request is null ? Task.CompletedTask : RespondAsync(request);
    }

    private async Task RespondAsync(BridgeRequest request)
    {
        BridgeMessage reply;
        try
        {
            reply = BridgeMessage.Success(request.Id, await DispatchAsync(request));
        }
        // Every request gets a reply, whatever went wrong, or the editor would wait for it forever.
        catch (Exception exception)
        {
            reply = BridgeMessage.Failure(request.Id, exception.Message);
        }

        await SendAsync(reply);
    }

    private Task SendAsync(BridgeMessage message) =>
        shell.SendAsync(JsonSerializer.Serialize(message, BridgeJsonContext.Default.BridgeMessage));

    private async Task<JsonElement> DispatchAsync(BridgeRequest request)
    {
        switch (request.Type)
        {
            case "openFile":
                return await OpenFileAsync();
            case "releaseFile":
                grants.Release(ReadId(request).Id);
                return Acknowledged;
            case "runJob":
                return await RunJobAsync(request);
            case "cancelJob":
                CancelJob();
                return Acknowledged;
            case "saveOutput":
                return await SaveOutputAsync(ReadId(request));
            case "releaseOutput":
                exports.Release(ReadId(request).Id);
                return Acknowledged;
            case "openFolder":
                return await OpenFolderAsync();
            case "fileState":
                return FileState(ReadId(request));
            case "pickDestination":
                return await PickDestinationAsync();
            case "saveOutputTo":
                return await SaveOutputToAsync(request);
            case "getUpdateStatus":
                return WatchUpdates();
            case "checkForUpdates":
                // The page follows the check through the status messages, so it doesn't wait for the download.
                _ = Updates.CheckAsync(CancellationToken.None);
                return Serialize(Updates.Status);
            case "setUpdateChecks":
                Updates.SetChecksEnabled(Read(request, BridgeJsonContext.Default.UpdateChecksPayload).Enabled);
                return Serialize(Updates.Status);
            case "restartToUpdate":
                Updates.RestartToUpdate();
                return Acknowledged;
            case "setAgentAccess":
                agentAccess = Read(request, BridgeJsonContext.Default.AgentAccessPayload).Enabled;
                return Acknowledged;
            case "agentResult":
                var result = Read(request, BridgeJsonContext.Default.AgentResultPayload);
                if (agentCalls.TryGetValue(result.CallId, out var answer))
                {
                    answer.TrySetResult(new AgentToolResult(result.IsError, result.Text));
                }

                return Acknowledged;
            default:
                throw new NotSupportedException($"The desktop host does not handle '{request.Type}'.");
        }
    }

    private UpdateCoordinator Updates => updates ?? throw new NotSupportedException("This copy of BangerClips doesn't update itself.");

    private static JsonElement Serialize(UpdateStatus status) =>
        JsonSerializer.SerializeToElement(status, BridgeJsonContext.Default.UpdateStatus);

    private static T Read<T>(BridgeRequest request, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo) =>
        request.Payload.Deserialize(typeInfo) ?? throw new ArgumentException($"'{request.Type}' needs a payload.");

    private static IdPayload ReadId(BridgeRequest request) =>
        request.Payload.Deserialize(BridgeJsonContext.Default.IdPayload) ??
        throw new ArgumentException($"'{request.Type}' needs an ID.");

    private async Task<JsonElement> OpenFileAsync()
    {
        var path = await shell.PickVideoAsync();
        if (path is null)
        {
            return JsonSerializer.SerializeToElement(null, BridgeJsonContext.Default.OpenedFileResult);
        }

        var file = grants.Grant(path);
        return JsonSerializer.SerializeToElement(
            new OpenedFileResult(file.Id, file.Name, file.Size, file.ContentType),
            BridgeJsonContext.Default.OpenedFileResult);
    }

    private async Task<JsonElement> RunJobAsync(BridgeRequest request)
    {
        var payload = request.Payload.Deserialize(BridgeJsonContext.Default.RunJobPayload) ??
            throw new ArgumentException("'runJob' needs a job and an input.");

        using var cancellation = new CancellationTokenSource();
        lock (sync)
        {
            if (runningJob is not null)
            {
                throw new InvalidOperationException("Another FFmpeg job is still running.");
            }

            runningJob = cancellation;
        }

        try
        {
            long lastReport = 0;
            var progress = new InlineProgress<TimeSpan>(written =>
            {
                var now = Stopwatch.GetTimestamp();
                if (lastReport == 0 || Stopwatch.GetElapsedTime(lastReport, now) >= ProgressInterval)
                {
                    lastReport = now;
                    _ = SendAsync(BridgeMessage.Progress(request.Id, written));
                }
            });

            var result = await runner.RunAsync(payload.Job, payload.InputFileId, progress, cancellation.Token);
            return JsonSerializer.SerializeToElement(
                new JobOutcomeResult("completed", result), BridgeJsonContext.Default.JobOutcomeResult);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            return JsonSerializer.SerializeToElement(
                new JobOutcomeResult("cancelled", null), BridgeJsonContext.Default.JobOutcomeResult);
        }
        finally
        {
            lock (sync)
            {
                runningJob = null;
            }
        }
    }

    private void CancelJob()
    {
        CancellationTokenSource? job;
        lock (sync)
        {
            job = runningJob;
        }

        try
        {
            job?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The job finished while the request was on its way.
        }
    }

    private async Task<JsonElement> OpenFolderAsync()
    {
        var path = await shell.PickFolderAsync("Choose a folder to clean up");
        if (path is null)
        {
            return JsonSerializer.SerializeToElement(null, BridgeJsonContext.Default.ScannedFolder);
        }

        var folder = await Task.Run(() => FolderScanner.Scan(path, grants));
        return JsonSerializer.SerializeToElement(folder, BridgeJsonContext.Default.ScannedFolder);
    }

    private JsonElement FileState(IdPayload payload)
    {
        FileStateResult? state = null;
        if (grants.TryGet(payload.Id, out var file))
        {
            var info = new FileInfo(file.Path);
            if (info.Exists)
            {
                state = new FileStateResult(info.Length, FolderScanner.LastModified(info));
            }
        }

        return JsonSerializer.SerializeToElement(state, BridgeJsonContext.Default.FileStateResult);
    }

    private async Task<JsonElement> PickDestinationAsync()
    {
        var path = await shell.PickFolderAsync("Choose where to save the exports");
        if (path is null)
        {
            return JsonSerializer.SerializeToElement(null, BridgeJsonContext.Default.DestinationResult);
        }

        var folder = new DestinationFolder(path);
        destination = folder;
        return JsonSerializer.SerializeToElement(new DestinationResult(folder.Name), BridgeJsonContext.Default.DestinationResult);
    }

    private async Task<JsonElement> SaveOutputToAsync(BridgeRequest request)
    {
        var payload = request.Payload.Deserialize(BridgeJsonContext.Default.SaveToPayload) ??
            throw new ArgumentException("'saveOutputTo' needs an ID and a path.");
        if (!exports.TryGet(payload.Id, out var path))
        {
            throw new FileNotFoundException("The export is no longer available.");
        }

        var folder = destination ?? throw new InvalidOperationException("Choose a destination folder first.");
        await folder.SaveAsync(path, payload.RelativePath, CancellationToken.None);
        return Acknowledged;
    }

    private async Task<JsonElement> SaveOutputAsync(IdPayload payload)
    {
        if (!exports.TryGet(payload.Id, out var path))
        {
            throw new FileNotFoundException("The export is no longer available.");
        }

        var destination = await shell.PickSaveLocationAsync(payload.FileName ?? Path.GetFileName(path));
        if (destination is null)
        {
            return JsonSerializer.SerializeToElement(new SaveResult(false), BridgeJsonContext.Default.SaveResult);
        }

        // Saving never replaces a file, so an original cannot be lost before the export has been checked.
        if (File.Exists(destination))
        {
            throw new IOException($"{Path.GetFileName(destination)} already exists. Choose a new name; BangerClips never replaces files.");
        }

        await Task.Run(() => File.Copy(path, destination, overwrite: false));
        return JsonSerializer.SerializeToElement(new SaveResult(true), BridgeJsonContext.Default.SaveResult);
    }
}
