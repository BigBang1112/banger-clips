namespace BangerClips.Desktop.Updates;

/// <summary>Finds, downloads, and installs new releases of an installed copy of the app.</summary>
internal interface IAppUpdater
{
    /// <summary>Whether this copy was installed, rather than run from a build or publish folder.</summary>
    bool IsInstalled { get; }

    string? CurrentVersion { get; }

    /// <returns>The newest release, or <see langword="null"/> when this copy is up to date.</returns>
    Task<AvailableUpdate?> CheckAsync(CancellationToken cancellationToken);

    Task DownloadAsync(AvailableUpdate update, Action<int> progress, CancellationToken cancellationToken);

    /// <summary>Installs a downloaded update once this process has exited, without starting the app again.</summary>
    void ApplyAfterExit(AvailableUpdate update);

    /// <summary>Exits, installs a downloaded update, and starts the new version.</summary>
    void ApplyAndRestart(AvailableUpdate update);
}
