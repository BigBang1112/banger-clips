using BangerClips.Desktop.Updates;

namespace BangerClips.Desktop.Tests.Support;

/// <summary>Stands in for Velopack: offers a preset release and records what was installed and how.</summary>
internal sealed class FakeUpdater : IAppUpdater
{
    public bool IsInstalled { get; init; } = true;

    public string? CurrentVersion { get; init; } = "1.0.0";

    public AvailableUpdate? Release { get; set; }

    public Exception? CheckFailure { get; set; }

    /// <summary>When set, a download waits for it, so a test can look at the status mid-download.</summary>
    public TaskCompletionSource? DownloadGate { get; set; }

    public int Checks { get; private set; }

    public AvailableUpdate? AppliedAfterExit { get; private set; }

    public AvailableUpdate? Restarted { get; private set; }

    public async Task<AvailableUpdate?> CheckAsync(CancellationToken cancellationToken)
    {
        Checks++;
        await Task.Yield();
        return CheckFailure is null ? Release : throw CheckFailure;
    }

    public async Task DownloadAsync(AvailableUpdate update, Action<int> progress, CancellationToken cancellationToken)
    {
        progress(40);
        if (DownloadGate is not null)
        {
            await DownloadGate.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        progress(100);
    }

    public void ApplyAfterExit(AvailableUpdate update) => AppliedAfterExit = update;

    public void ApplyAndRestart(AvailableUpdate update) => Restarted = update;
}
