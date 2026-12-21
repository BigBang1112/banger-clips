using System.Text;
using BangerClips.Core.Agents;
using BangerClips.Desktop.Agents;
using BangerClips.Desktop.Tests.Support;

namespace BangerClips.Desktop.Tests.Integration;

[IntegrationTest]
public sealed class AgentPipeServerTests
{
    private static string UniquePipe() => $"BangerClips.Tests.{Guid.NewGuid():N}";

    private static Task<AgentToolResult> Echo(AgentPipeRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(new AgentToolResult(false, $"{request.Tool} {request.Arguments.GetRawText()}"));

    [Test]
    public async Task CallsAreAnsweredUntilTheServerStops(CancellationToken cancellationToken)
    {
        var name = UniquePipe();
        using var stop = new CancellationTokenSource();
        var running = new AgentPipeServer(name, Echo).RunAsync(stop.Token);

        var first = await PipeClient.CallAsync(name, "get_editor_state", "{}", cancellationToken);
        var second = await PipeClient.CallAsync(name, "set_trim_range", """{"startMilliseconds":1}""", cancellationToken);

        await Assert.That(first).IsEqualTo(new AgentToolResult(false, "get_editor_state {}"));
        await Assert.That(second).IsEqualTo(new AgentToolResult(false, """set_trim_range {"startMilliseconds":1}"""));
        await stop.CancelAsync();
        await Assert.That(await running).IsTrue();
        await Assert.That(() => PipeClient.ConnectAsync(name, cancellationToken)).Throws<TimeoutException>();
    }

    [Test]
    public async Task CallsOverlapWhileOneIsStillRunning(CancellationToken cancellationToken)
    {
        var name = UniquePipe();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var stop = new CancellationTokenSource();
        var running = new AgentPipeServer(name, async (request, token) =>
        {
            if (request.Tool == "slow")
            {
                await release.Task.WaitAsync(token);
            }

            return new AgentToolResult(false, request.Tool);
        }).RunAsync(stop.Token);

        var slow = PipeClient.CallAsync(name, "slow", "{}", cancellationToken);
        var quick = await PipeClient.CallAsync(name, "quick", "{}", cancellationToken);
        release.SetResult();

        await Assert.That(quick?.Text).IsEqualTo("quick");
        await Assert.That((await slow)?.Text).IsEqualTo("slow");
        await stop.CancelAsync();
        await running;
    }

    [Test]
    public async Task ASecondServerCannotTakeTheName(CancellationToken cancellationToken)
    {
        var name = UniquePipe();
        using var stop = new CancellationTokenSource();
        var running = new AgentPipeServer(name, Echo).RunAsync(stop.Token);
        await (await PipeClient.ConnectAsync(name, cancellationToken)).DisposeAsync();

        var second = await new AgentPipeServer(name, Echo).RunAsync(cancellationToken);

        await Assert.That(second).IsFalse();
        await stop.CancelAsync();
        await running;
    }

    [Test]
    public async Task MalformedRequestsGetAnErrorAndDontStopTheServer(CancellationToken cancellationToken)
    {
        var name = UniquePipe();
        using var stop = new CancellationTokenSource();
        var running = new AgentPipeServer(name, Echo).RunAsync(stop.Token);

        await using (var pipe = await PipeClient.ConnectAsync(name, cancellationToken))
        {
            await pipe.WriteAsync(Encoding.UTF8.GetBytes("this is not json\n"), cancellationToken);
            var answer = await AgentPipe.ReadAsync(pipe, AgentJsonContext.Default.AgentToolResult, cancellationToken);
            await Assert.That(answer?.IsError).IsTrue();
            await Assert.That(answer?.Text).Contains("malformed");
        }

        await using (var silent = await PipeClient.ConnectAsync(name, cancellationToken))
        {
            // A client that disconnects without asking anything is let go.
        }

        var after = await PipeClient.CallAsync(name, "get_editor_state", "{}", cancellationToken);
        await Assert.That(after?.IsError).IsFalse();
        await stop.CancelAsync();
        await running;
    }
}
