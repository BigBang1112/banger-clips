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

    private async ValueTask<T> CallAsync<T>(string identifier, params object?[] arguments)
    {
        var editor = await GetModuleAsync();
        try
        {
            return await editor.InvokeAsync<T>(identifier, arguments);
        }
        catch (JSException exception)
        {
            throw new EditorInteropException(exception.Message, exception);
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
            throw new EditorInteropException(exception.Message, exception);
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
