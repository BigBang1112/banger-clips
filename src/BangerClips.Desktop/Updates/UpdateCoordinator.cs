namespace BangerClips.Desktop.Updates;

/// <summary>
/// Checks for, downloads, and installs updates. A found update downloads in the background and installs when the app
/// quits; restarting to install it sooner is refused while an export runs.
/// </summary>
/// <param name="exporting">Whether an export or other FFmpeg job is running.</param>
internal sealed class UpdateCoordinator(IAppUpdater updater, UpdateSettings settings, Func<bool> exporting)
{
    private readonly Lock sync = new();
    private UpdateStatus status = new(
        updater.IsInstalled ? UpdateState.Idle : UpdateState.NotInstalled,
        updater.CurrentVersion,
        settings.CheckForUpdates);

    public event Action<UpdateStatus>? Changed;

    public UpdateStatus Status
    {
        get
        {
            lock (sync)
            {
                return status;
            }
        }
    }

    /// <summary>Checks once at startup, unless this copy isn't installed or the user turned checks off.</summary>
    public Task StartAsync(CancellationToken cancellationToken) =>
        updater.IsInstalled && settings.CheckForUpdates ? CheckAsync(cancellationToken) : Task.CompletedTask;

    /// <summary>Checks now and downloads what it finds; does nothing while a check or download is under way.</summary>
    public async Task CheckAsync(CancellationToken cancellationToken)
    {
        lock (sync)
        {
            if (status.State is UpdateState.NotInstalled or UpdateState.Checking or UpdateState.Downloading or UpdateState.Ready)
            {
                return;
            }
        }

        Publish(Status with { State = UpdateState.Checking, Problem = null, Percent = null });
        try
        {
            if (await updater.CheckAsync(cancellationToken) is not { } update)
            {
                Publish(Status with { State = UpdateState.UpToDate, Update = null });
                return;
            }

            Publish(Status with { State = UpdateState.Downloading, Update = update, Percent = 0 });
            await updater.DownloadAsync(update, percent => Publish(Status with { Percent = Math.Clamp(percent, 0, 100) }), cancellationToken);
            Publish(Status with { State = UpdateState.Ready, Percent = 100 });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Publish(Status with { State = UpdateState.Idle, Percent = null });
        }
        // An offline machine or an unreachable release feed is reported; the app keeps working as it is.
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Publish(Status with { State = UpdateState.Failed, Percent = null, Problem = $"The update check failed: {exception.Message}" });
        }
    }

    public void SetChecksEnabled(bool enabled)
    {
        settings.SetCheckForUpdates(enabled);
        Publish(Status with { ChecksEnabled = enabled });
    }

    /// <exception cref="InvalidOperationException">No update is ready, or an export is running.</exception>
    public void RestartToUpdate()
    {
        var current = Status;
        if (current is not { State: UpdateState.Ready, Update: { } update })
        {
            throw new InvalidOperationException("No update is ready to install.");
        }

        if (exporting())
        {
            throw new InvalidOperationException("An export is running. Let it finish or cancel it, then restart to update.");
        }

        updater.ApplyAndRestart(update);
    }

    /// <summary>Hands a downloaded update to the installer, which waits for the app to exit.</summary>
    /// <returns>Whether an update will be installed.</returns>
    public bool ApplyOnExit()
    {
        if (Status is not { State: UpdateState.Ready, Update: { } update })
        {
            return false;
        }

        updater.ApplyAfterExit(update);
        return true;
    }

    private void Publish(UpdateStatus next)
    {
        lock (sync)
        {
            status = next with { Revision = status.Revision + 1 };
            next = status;
        }

        Changed?.Invoke(next);
    }
}
