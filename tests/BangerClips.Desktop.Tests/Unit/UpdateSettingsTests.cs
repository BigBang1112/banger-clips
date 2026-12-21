using BangerClips.Desktop.Tests.Support;
using BangerClips.Desktop.Updates;

namespace BangerClips.Desktop.Tests.Unit;

[UnitTest]
public sealed class UpdateSettingsTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("bangerclips-settings-");

    private string SettingsPath => Path.Combine(folder.FullName, "BangerClips", "settings.json");

    public void Dispose() => folder.Delete(recursive: true);

    [Test]
    public async Task Load_NoFile_ChecksForUpdates()
    {
        // Act
        var settings = UpdateSettings.Load(SettingsPath);

        // Assert
        await Assert.That(settings.CheckForUpdates).IsTrue();
    }

    [Test]
    public async Task Load_DamagedFile_FallsBackToChecking()
    {
        // Arrange
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        await File.WriteAllTextAsync(SettingsPath, "{ not json");

        // Act
        var settings = UpdateSettings.Load(SettingsPath);

        // Assert
        await Assert.That(settings.CheckForUpdates).IsTrue();
    }

    [Test]
    public async Task SetCheckForUpdates_TurnedOff_WritesItAndLeavesNoTemporaryFile()
    {
        // Arrange
        var settings = UpdateSettings.Load(SettingsPath);

        // Act
        settings.SetCheckForUpdates(false);

        // Assert
        await Assert.That(await File.ReadAllTextAsync(SettingsPath)).IsEqualTo("""{"checkForUpdates":false}""");
        await Assert.That(File.Exists(SettingsPath + ".tmp")).IsFalse();
        await Assert.That(UpdateSettings.Load(SettingsPath).CheckForUpdates).IsFalse();
    }
}
