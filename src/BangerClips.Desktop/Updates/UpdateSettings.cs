using System.Text.Json;

namespace BangerClips.Desktop.Updates;

/// <summary>
/// The user's update preference, kept apart from the install folder so updates and reinstalls leave it alone.
/// </summary>
internal sealed class UpdateSettings
{
    private readonly string path;

    private UpdateSettings(string path)
    {
        this.path = path;
    }

    public static string DefaultPath { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BangerClips", "settings.json");

    public bool CheckForUpdates { get; private set; } = true;

    public static UpdateSettings Load(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var settings = new UpdateSettings(path);
        try
        {
            using var file = File.OpenRead(path);
            if (JsonSerializer.Deserialize(file, UpdateSettingsJsonContext.Default.StoredSettings) is { } stored)
            {
                settings.CheckForUpdates = stored.CheckForUpdates;
            }
        }
        // A missing or damaged file means the defaults, which check for updates.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
        }

        return settings;
    }

    public void SetCheckForUpdates(bool enabled)
    {
        CheckForUpdates = enabled;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // Written beside the file and moved over it, so a crash mid-write can't leave half a file.
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(new StoredSettings(enabled), UpdateSettingsJsonContext.Default.StoredSettings));
        File.Move(temporary, path, overwrite: true);
    }
}
