using Velopack;
using Velopack.Sources;

namespace BangerClips.Desktop.Updates;

/// <summary>Updates the installed app from its GitHub releases with Velopack, skipping pre-releases.</summary>
internal sealed class VelopackUpdater(UpdateManager manager) : IAppUpdater
{
    public const string RepositoryUrl = "https://github.com/BigBang1112/banger-clips";

    /// <summary>Names a folder of packed releases to update from instead, so an update can be tried without publishing it.</summary>
    public const string SourceVariable = "BANGERCLIPS_UPDATE_SOURCE";

    private UpdateInfo? found;

    public static VelopackUpdater Create()
    {
        IUpdateSource source = Environment.GetEnvironmentVariable(SourceVariable) is { Length: > 0 } folder
            ? new SimpleFileSource(new DirectoryInfo(folder))
            : new GithubSource(RepositoryUrl, accessToken: null, prerelease: false);
        return new VelopackUpdater(new UpdateManager(source));
    }

    public bool IsInstalled => manager.IsInstalled;

    public string? CurrentVersion => manager.CurrentVersion?.ToString();

    public async Task<AvailableUpdate?> CheckAsync(CancellationToken cancellationToken)
    {
        // Velopack's check takes no token, so a slow feed is abandoned rather than holding up the app's exit.
        found = await manager.CheckForUpdatesAsync().WaitAsync(cancellationToken);
        return found is null
            ? null
            : new AvailableUpdate(found.TargetFullRelease.Version.ToString(), found.TargetFullRelease.NotesMarkdown, found.DeltasToTarget.Length > 0);
    }

    public Task DownloadAsync(AvailableUpdate update, Action<int> progress, CancellationToken cancellationToken) =>
        manager.DownloadUpdatesAsync(Found(update), progress, cancellationToken);

    public void ApplyAfterExit(AvailableUpdate update) =>
        manager.WaitExitThenApplyUpdates(Found(update).TargetFullRelease, silent: true, restart: false, []);

    public void ApplyAndRestart(AvailableUpdate update) => manager.ApplyUpdatesAndRestart(Found(update).TargetFullRelease);

    private UpdateInfo Found(AvailableUpdate update) =>
        found is not null && found.TargetFullRelease.Version.ToString() == update.Version
            ? found
            : throw new InvalidOperationException($"Version {update.Version} was not found by the last check.");
}
