using BangerClips.Desktop.Tests.Support;
using BangerClips.Desktop.Updates;
using TUnit.Assertions.Enums;

namespace BangerClips.Desktop.Tests.Unit;

[UnitTest]
public sealed class UpdateCoordinatorTests : IDisposable
{
    private static readonly AvailableUpdate Release = new("1.1.0", "Faster exports.", IsDelta: true);

    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("bangerclips-settings-");

    private UpdateSettings Settings() => UpdateSettings.Load(Path.Combine(folder.FullName, "settings.json"));

    public void Dispose() => folder.Delete(recursive: true);

    [Test]
    public async Task StartAsync_NotInstalled_NeverChecks()
    {
        // Arrange
        var updater = new FakeUpdater { IsInstalled = false, Release = Release };
        var coordinator = new UpdateCoordinator(updater, Settings(), () => false);

        // Act
        await coordinator.StartAsync(CancellationToken.None);
        await coordinator.CheckAsync(CancellationToken.None);

        // Assert
        await Assert.That(updater.Checks).IsEqualTo(0);
        await Assert.That(coordinator.Status.State).IsEqualTo(UpdateState.NotInstalled);
    }

    [Test]
    public async Task StartAsync_ChecksTurnedOff_DoesNotCheckButOnDemandCheckStillWorks()
    {
        // Arrange
        var settings = Settings();
        settings.SetCheckForUpdates(false);
        var updater = new FakeUpdater { Release = Release };
        var coordinator = new UpdateCoordinator(updater, settings, () => false);

        // Act
        await coordinator.StartAsync(CancellationToken.None);
        var checksAtStart = updater.Checks;
        await coordinator.CheckAsync(CancellationToken.None);

        // Assert
        await Assert.That(checksAtStart).IsEqualTo(0);
        await Assert.That(coordinator.Status.State).IsEqualTo(UpdateState.Ready);
        await Assert.That(coordinator.Status.ChecksEnabled).IsFalse();
    }

    [Test]
    public async Task CheckAsync_ReleaseFound_DownloadsItAndReportsEachStep()
    {
        // Arrange
        var updater = new FakeUpdater { Release = Release };
        var coordinator = new UpdateCoordinator(updater, Settings(), () => false);
        var seen = new List<UpdateStatus>();
        coordinator.Changed += seen.Add;

        // Act
        await coordinator.CheckAsync(CancellationToken.None);

        // Assert
        await Assert.That(seen.Select(status => status.State).Distinct())
            .IsEquivalentTo([UpdateState.Checking, UpdateState.Downloading, UpdateState.Ready], CollectionOrdering.Matching);
        await Assert.That(seen.Where(status => status.State == UpdateState.Downloading).Select(status => status.Percent))
            .Contains(40);
        await Assert.That(seen.Select(status => status.Revision)).IsEquivalentTo(Enumerable.Range(1, seen.Count), CollectionOrdering.Matching);
        await Assert.That(coordinator.Status)
            .IsEqualTo(new UpdateStatus(UpdateState.Ready, "1.0.0", true, Release, 100, Revision: seen.Count));
    }

    [Test]
    public async Task CheckAsync_NoRelease_ReportsUpToDateAndInstallsNothingOnExit()
    {
        // Arrange
        var updater = new FakeUpdater();
        var coordinator = new UpdateCoordinator(updater, Settings(), () => false);

        // Act
        await coordinator.CheckAsync(CancellationToken.None);
        var applied = coordinator.ApplyOnExit();

        // Assert
        await Assert.That(coordinator.Status.State).IsEqualTo(UpdateState.UpToDate);
        await Assert.That(applied).IsFalse();
        await Assert.That(updater.AppliedAfterExit).IsNull();
    }

    [Test]
    public async Task CheckAsync_FeedUnreachable_ReportsWhyAndCanBeRetried()
    {
        // Arrange
        var updater = new FakeUpdater { Release = Release, CheckFailure = new HttpRequestException("No route to host.") };
        var coordinator = new UpdateCoordinator(updater, Settings(), () => false);

        // Act
        await coordinator.CheckAsync(CancellationToken.None);
        var failed = coordinator.Status;
        updater.CheckFailure = null;
        await coordinator.CheckAsync(CancellationToken.None);

        // Assert
        await Assert.That(failed.State).IsEqualTo(UpdateState.Failed);
        await Assert.That(failed.Problem).IsEqualTo("The update check failed: No route to host.");
        await Assert.That(coordinator.Status.State).IsEqualTo(UpdateState.Ready);
        await Assert.That(coordinator.Status.Problem).IsNull();
    }

    [Test]
    public async Task CheckAsync_WhileDownloading_DoesNotCheckAgain()
    {
        // Arrange
        var updater = new FakeUpdater { Release = Release, DownloadGate = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        var coordinator = new UpdateCoordinator(updater, Settings(), () => false);
        var downloading = coordinator.CheckAsync(CancellationToken.None);
        while (coordinator.Status.State != UpdateState.Downloading)
        {
            await Task.Delay(5);
        }

        // Act
        await coordinator.CheckAsync(CancellationToken.None);
        updater.DownloadGate.SetResult();
        await downloading;

        // Assert
        await Assert.That(updater.Checks).IsEqualTo(1);
        await Assert.That(coordinator.Status.State).IsEqualTo(UpdateState.Ready);
    }

    [Test]
    public async Task CheckAsync_CancelledMidDownload_ReturnsToIdleAndInstallsNothingOnExit()
    {
        // Arrange
        var updater = new FakeUpdater { Release = Release, DownloadGate = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        var coordinator = new UpdateCoordinator(updater, Settings(), () => false);
        using var lifetime = new CancellationTokenSource();
        var downloading = coordinator.CheckAsync(lifetime.Token);
        while (coordinator.Status.State != UpdateState.Downloading)
        {
            await Task.Delay(5);
        }

        // Act
        await lifetime.CancelAsync();
        await downloading;

        // Assert
        await Assert.That(coordinator.Status.State).IsEqualTo(UpdateState.Idle);
        await Assert.That(coordinator.ApplyOnExit()).IsFalse();
    }

    [Test]
    public async Task RestartToUpdate_ExportRunning_RefusesAndLeavesUpdateForExit()
    {
        // Arrange
        var updater = new FakeUpdater { Release = Release };
        var exporting = true;
        var coordinator = new UpdateCoordinator(updater, Settings(), () => exporting);
        await coordinator.CheckAsync(CancellationToken.None);

        // Act & Assert
        await Assert.That(coordinator.RestartToUpdate).Throws<InvalidOperationException>()
            .WithMessage("An export is running. Let it finish or cancel it, then restart to update.");
        await Assert.That(updater.Restarted).IsNull();
        exporting = false;
        coordinator.RestartToUpdate();
        await Assert.That(updater.Restarted).IsEqualTo(Release);
    }

    [Test]
    public async Task RestartToUpdate_NothingDownloaded_Refuses()
    {
        // Arrange
        var updater = new FakeUpdater();
        var coordinator = new UpdateCoordinator(updater, Settings(), () => false);

        // Act & Assert
        await Assert.That(coordinator.RestartToUpdate).Throws<InvalidOperationException>()
            .WithMessage("No update is ready to install.");
        await Assert.That(updater.Restarted).IsNull();
    }

    [Test]
    public async Task ApplyOnExit_UpdateDownloaded_HandsItToTheInstaller()
    {
        // Arrange
        var updater = new FakeUpdater { Release = Release };
        var coordinator = new UpdateCoordinator(updater, Settings(), () => true);
        await coordinator.StartAsync(CancellationToken.None);

        // Act
        var applied = coordinator.ApplyOnExit();

        // Assert
        await Assert.That(applied).IsTrue();
        await Assert.That(updater.AppliedAfterExit).IsEqualTo(Release);
        await Assert.That(updater.Restarted).IsNull();
    }

    [Test]
    public async Task SetChecksEnabled_TurnedOff_IsRememberedForNextStart()
    {
        // Arrange
        var coordinator = new UpdateCoordinator(new FakeUpdater(), Settings(), () => false);
        UpdateStatus? reported = null;
        coordinator.Changed += status => reported = status;

        // Act
        coordinator.SetChecksEnabled(false);

        // Assert
        await Assert.That(reported?.ChecksEnabled ?? true).IsFalse();
        await Assert.That(Settings().CheckForUpdates).IsFalse();
    }
}
