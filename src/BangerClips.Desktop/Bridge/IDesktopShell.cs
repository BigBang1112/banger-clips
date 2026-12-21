namespace BangerClips.Desktop.Bridge;

internal interface IDesktopShell
{
    /// <returns>The chosen path, or <see langword="null"/> when the user cancelled.</returns>
    Task<string?> PickVideoAsync();

    /// <returns>The chosen path, or <see langword="null"/> when the user cancelled.</returns>
    Task<string?> PickSaveLocationAsync(string suggestedName);

    Task SendAsync(string message);
}
