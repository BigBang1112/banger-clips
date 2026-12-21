using BangerClips.Core.Jobs;
using BangerClips.Core.Tests.Support;

namespace BangerClips.Core.Tests.Unit;

[UnitTest]
public sealed class SerialJobRunnerTests
{
    private static readonly FfmpegJob Job = FfmpegJobs.Probe();

    [Test]
    public async Task RunAsync_WhileAJobRuns_StartsTheNextOnlyAfterIt()
    {
        // Arrange
        using var inner = new HeldRunner();
        using var runner = new SerialJobRunner(inner);

        // Act
        var running = runner.RunAsync(Job, "a", null, CancellationToken.None).AsTask();
        var waiting = runner.RunAsync(Job, "b", null, CancellationToken.None).AsTask();
        var startedWhileRunning = inner.Started.ToList();
        inner.ReleaseFirst();
        await Task.WhenAll(running, waiting);

        // Assert
        await Assert.That(startedWhileRunning).IsEquivalentTo(["a"]);
        await Assert.That(inner.Started).IsEquivalentTo(["a", "b"]);
    }

    [Test]
    public async Task RunAsync_CancelledWhileWaiting_NeverStartsTheJob()
    {
        // Arrange
        using var inner = new HeldRunner();
        using var runner = new SerialJobRunner(inner);
        using var cancellation = new CancellationTokenSource();
        var running = runner.RunAsync(Job, "a", null, CancellationToken.None).AsTask();
        var waiting = runner.RunAsync(Job, "b", null, cancellation.Token).AsTask();

        // Act
        await cancellation.CancelAsync();
        var cancelled = false;
        try
        {
            await waiting;
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }

        inner.ReleaseFirst();
        await running;

        // Assert
        await Assert.That(cancelled).IsTrue();
        await Assert.That(inner.Started).IsEquivalentTo(["a"]);
    }

    [Test]
    public async Task RunAsync_JobThrows_LetsTheNextJobRun()
    {
        // Arrange
        var inner = new ScriptedRunner()
            .Then((_, _, _) => throw new InvalidDataException("broken"))
            .ThenExit(0);
        using var runner = new SerialJobRunner(inner);

        // Act
        await Assert.That(() => runner.RunAsync(Job, "a", null, CancellationToken.None).AsTask()).Throws<InvalidDataException>();
        var result = await runner.RunAsync(Job, "b", null, CancellationToken.None);

        // Assert
        await Assert.That(result.Succeeded).IsTrue();
    }

    [Test]
    public async Task ReleaseOutputAsync_Always_PassesThrough()
    {
        // Arrange
        var inner = new ScriptedRunner();
        using var runner = new SerialJobRunner(inner);

        // Act
        await runner.ReleaseOutputAsync("output-1");

        // Assert
        await Assert.That(inner.Released).IsEquivalentTo(["output-1"]);
    }
}
