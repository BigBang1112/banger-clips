using System.Collections.Concurrent;
using System.Text.Json;
using BangerClips.Desktop.Bridge;

namespace BangerClips.Desktop.Tests.Support;

/// <summary>Stands in for the PhotinoX window: answers dialogs with preset paths and keeps every sent message.</summary>
internal sealed class FakeShell : IDesktopShell
{
    private readonly ConcurrentQueue<JsonElement> sent = new();
    private readonly TaskCompletionSource firstProgress = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public string? OpenPath { get; set; }

    public string? SavePath { get; set; }

    public string? LastSuggestedName { get; private set; }

    /// <summary>The answers to the next folder dialogs, in order; an empty queue answers as if cancelled.</summary>
    public Queue<string?> FolderPaths { get; } = new();

    public async Task WaitForProgressAsync(CancellationToken cancellationToken) =>
        await firstProgress.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);

    public IReadOnlyCollection<JsonElement> Sent => sent;

    public Task<string?> PickVideoAsync() => Task.FromResult(OpenPath);

    public Task<string?> PickSaveLocationAsync(string suggestedName)
    {
        LastSuggestedName = suggestedName;
        return Task.FromResult(SavePath);
    }

    public Task<string?> PickFolderAsync(string title) =>
        Task.FromResult(FolderPaths.TryDequeue(out var path) ? path : null);

    public Task SendAsync(string message)
    {
        using var document = JsonDocument.Parse(message);
        var element = document.RootElement.Clone();
        sent.Enqueue(element);
        if (element.GetProperty("kind").GetString() == "progress")
        {
            firstProgress.TrySetResult();
        }

        return Task.CompletedTask;
    }

    public async Task<JsonElement> WaitForMessageAsync(string kind, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        while (true)
        {
            if (sent.FirstOrDefault(message => message.GetProperty("kind").GetString() == kind) is { ValueKind: JsonValueKind.Object } found)
            {
                return found;
            }

            await Task.Delay(10, timeout.Token).ConfigureAwait(false);
        }
    }

    public JsonElement ResponseTo(int id) => sent.Single(message =>
        message.GetProperty("kind").GetString() == "response" && message.GetProperty("id").GetInt32() == id);
}
