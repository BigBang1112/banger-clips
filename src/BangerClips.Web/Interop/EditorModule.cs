using System.Text.Json;
using BangerClips.Core.Jobs;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace BangerClips.Web.Interop;

/// <summary>The editor's browser module. Only file IDs, timing, and status pass through it; file bytes stay in the browser.</summary>
/// <exception cref="EditorInteropException">Thrown by every call that fails in the browser.</exception>
public sealed class EditorModule(IJSRuntime js) : IAsyncDisposable
{
    private Task<IJSObjectReference>? loading;
    private IJSObjectReference? module;

    private async ValueTask<IJSObjectReference> GetModuleAsync()
    {
        try
        {
            return module ??= await (loading ??= js.InvokeAsync<IJSObjectReference>("import", "./js/editor.js").AsTask());
        }
        catch (JSException exception)
        {
            loading = null;
            throw new EditorInteropException("The editor's browser module failed to load.", exception);
        }
    }

    // Blazor follows the script's error message with its stack, which means nothing to the user who reads it.
    private static string Describe(JSException exception) =>
        exception.Message.Split('\n', 2)[0];

    private async ValueTask<T> CallAsync<T>(string identifier, params object?[] arguments)
    {
        var editor = await GetModuleAsync();
        try
        {
            return await editor.InvokeAsync<T>(identifier, arguments);
        }
        catch (JSException exception)
        {
            throw new EditorInteropException(Describe(exception), exception);
        }
    }

    private async ValueTask CallAsync(string identifier, params object?[] arguments)
    {
        var editor = await GetModuleAsync();
        try
        {
            await editor.InvokeVoidAsync(identifier, arguments);
        }
        catch (JSException exception)
        {
            throw new EditorInteropException(Describe(exception), exception);
        }
    }

    public ValueTask<IJSObjectReference> AttachFileSourceAsync<TListener>(
        ElementReference input,
        ElementReference dropZone,
        DotNetObjectReference<TListener> listener)
        where TListener : class =>
        CallAsync<IJSObjectReference>("attachFileSource", input, dropZone, listener);

    public ValueTask OpenFilePickerAsync(ElementReference input) => CallAsync("openFilePicker", input);

    public ValueTask ReleaseFileAsync(string fileId) => CallAsync("releaseFile", fileId);

    public ValueTask ShowPreviewAsync(ElementReference video, string fileId) => CallAsync("showPreview", video, fileId);

    public ValueTask ClearPreviewAsync(ElementReference video) => CallAsync("clearPreview", video);

    public ValueTask<long> GetPreviewPositionAsync(ElementReference video) =>
        CallAsync<long>("getPreviewPosition", video);

    public ValueTask SeekPreviewAsync(ElementReference video, long milliseconds) =>
        CallAsync("seekPreview", video, milliseconds);

    /// <summary>Draws the clip's frames along a trim timeline and moves its playhead with the preview, until disposed.</summary>
    public ValueTask<IJSObjectReference> AttachTimelineAsync(
        ElementReference track,
        ElementReference canvas,
        ElementReference playhead,
        ElementReference clock,
        ElementReference video,
        string fileId,
        long durationMilliseconds) =>
        CallAsync<IJSObjectReference>("attachTimeline", track, canvas, playhead, clock, video, fileId, durationMilliseconds);

    public ValueTask SetInputValueAsync(ElementReference input, long value) => CallAsync("setInputValue", input, value);

    public ValueTask<RuntimeInfo> DescribeRuntimeAsync() => CallAsync<RuntimeInfo>("describeRuntime");

    public ValueTask<JobOutcome> RunJobAsync(
        FfmpegJob job,
        string inputFileId,
        DotNetObjectReference<JobProgressSink> progress) =>
        CallAsync<JobOutcome>(
            "runJob",
            JsonSerializer.SerializeToElement(job, JobsJsonContext.Default.FfmpegJob),
            inputFileId,
            progress);

    public ValueTask CancelJobAsync() => CallAsync("cancelJob");

    /// <returns>Whether the export was saved; <see langword="false"/> when the user cancelled the save dialog.</returns>
    public ValueTask<bool> SaveOutputAsync(string outputId, string fileName) =>
        CallAsync<bool>("saveOutput", outputId, fileName);

    public ValueTask ReleaseOutputAsync(string outputId) => CallAsync("releaseOutput", outputId);

    /// <summary>Reports folders chosen through <paramref name="input"/> to the listener's <c>OnFolderScanned</c>.</summary>
    public ValueTask<IJSObjectReference> AttachFolderInputAsync<TListener>(
        ElementReference input,
        DotNetObjectReference<TListener> listener)
        where TListener : class =>
        CallAsync<IJSObjectReference>("attachFolderInput", input, listener);

    /// <returns>
    /// The scanned folder, or <see langword="null"/> when the user cancelled or the browser has no folder picker, in
    /// which case the folder input opens and reports the folder itself.
    /// </returns>
    public ValueTask<ScannedFolder?> PickFolderAsync(ElementReference input) => CallAsync<ScannedFolder?>("pickFolder", input);

    /// <returns>The file's current state, or <see langword="null"/> when it is gone or can no longer be read.</returns>
    public ValueTask<FileState?> GetFileStateAsync(string fileId) => CallAsync<FileState?>("fileState", fileId);

    /// <returns>Where exports will go, or <see langword="null"/> when the user cancelled.</returns>
    public ValueTask<SaveDestination?> PickDestinationAsync() => CallAsync<SaveDestination?>("pickDestination");

    /// <summary>Saves an export under the chosen destination; it fails rather than replace a file.</summary>
    public ValueTask SaveOutputToAsync(string outputId, string relativePath) =>
        CallAsync("saveOutputTo", outputId, relativePath);

    /// <summary>Offers the tools to agents, which call back into <paramref name="handler"/>'s <c>CallToolAsync</c>.</summary>
    public ValueTask EnableAgentToolsAsync<THandler>(string toolsJson, DotNetObjectReference<THandler> handler)
        where THandler : class =>
        CallAsync("enableAgentTools", toolsJson, handler);

    public ValueTask DisableAgentToolsAsync() => CallAsync("disableAgentTools");

    /// <returns>The update status, or <see langword="null"/> outside the desktop app.</returns>
    public ValueTask<UpdateStatus?> GetUpdateStatusAsync() => CallAsync<UpdateStatus?>("getUpdateStatus");

    /// <summary>Calls <paramref name="listener"/>'s <c>OnUpdateStatus</c> whenever the status changes, until disposed.</summary>
    public ValueTask<IJSObjectReference> WatchUpdatesAsync<TListener>(DotNetObjectReference<TListener> listener)
        where TListener : class =>
        CallAsync<IJSObjectReference>("watchUpdates", listener);

    /// <summary>Starts a check, which downloads what it finds; the status changes report how it goes.</summary>
    public ValueTask<UpdateStatus> CheckForUpdatesAsync() => CallAsync<UpdateStatus>("checkForUpdates");

    public ValueTask<UpdateStatus> SetUpdateChecksAsync(bool enabled) => CallAsync<UpdateStatus>("setUpdateChecks", enabled);

    /// <summary>Quits and installs the downloaded update; refused while an export runs.</summary>
    public ValueTask RestartToUpdateAsync() => CallAsync("restartToUpdate");

    public ValueTask PlayPreviewAsync(ElementReference video, long fromMilliseconds, long toMilliseconds) =>
        CallAsync("playPreview", video, fromMilliseconds, toMilliseconds);

    public async ValueTask DisposeAsync()
    {
        if (module is not null)
        {
            try
            {
                await module.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
            }
        }
    }
}
