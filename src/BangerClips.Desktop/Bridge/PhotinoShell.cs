using Photino.NET;

namespace BangerClips.Desktop.Bridge;

internal sealed class PhotinoShell(PhotinoWindow window) : IDesktopShell
{
    private static readonly (string Name, string[] Extensions)[] VideoFilters =
    [
        ("Videos", ["*.mp4", "*.m4v", "*.mov", "*.mkv", "*.webm"]),
        ("All files", ["*.*"])
    ];

    public async Task<string?> PickVideoAsync()
    {
        var paths = await window.ShowOpenFileAsync("Open video", null, false, VideoFilters);
        return paths is { Length: > 0 } ? paths[0] : null;
    }

    public async Task<string?> PickSaveLocationAsync(string suggestedName)
    {
        var extension = Path.GetExtension(suggestedName);
        (string, string[])[] filters = extension.Length > 0
            ? [($"{extension.TrimStart('.').ToUpperInvariant()} video", [$"*{extension}"])]
            : [("All files", ["*.*"])];
        var path = await window.ShowSaveFileAsync("Save trimmed clip", null, filters, suggestedName);
        return string.IsNullOrEmpty(path) ? null : path;
    }

    public async Task<string?> PickFolderAsync(string title)
    {
        var paths = await window.ShowOpenFolderAsync(title, null, false);
        return paths is { Length: > 0 } ? paths[0] : null;
    }

    public Task SendAsync(string message) => window.SendWebMessageAsync(message, CancellationToken.None);
}
