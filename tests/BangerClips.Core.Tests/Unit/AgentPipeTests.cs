using System.Text;
using System.Text.Json;
using BangerClips.Core.Agents;
using BangerClips.Core.Tests.Support;

namespace BangerClips.Core.Tests.Unit;

[UnitTest]
public sealed class AgentPipeTests
{
    [Test]
    public async Task WriteAsync_Request_WritesOneJsonLine()
    {
        // Arrange
        using var stream = new MemoryStream();
        using var arguments = JsonDocument.Parse("""{"clipId":"x"}""");

        // Act
        await AgentPipe.WriteAsync(stream, new AgentPipeRequest("get_trim_suggestion", arguments.RootElement), AgentJsonContext.Default.AgentPipeRequest, CancellationToken.None);

        // Assert
        await Assert.That(Encoding.UTF8.GetString(stream.ToArray())).IsEqualTo("""{"tool":"get_trim_suggestion","arguments":{"clipId":"x"}}""" + "\n");
    }

    [Test]
    public async Task ReadAsync_WrittenResult_RoundTrips()
    {
        // Arrange
        using var stream = new MemoryStream();
        var written = AgentToolResult.Failure("Agent access is off.");
        await AgentPipe.WriteAsync(stream, written, AgentJsonContext.Default.AgentToolResult, CancellationToken.None);
        stream.Position = 0;

        // Act
        var read = await AgentPipe.ReadAsync(stream, AgentJsonContext.Default.AgentToolResult, CancellationToken.None);

        // Assert
        await Assert.That(read).IsEqualTo(written);
    }

    [Test]
    public async Task ReadAsync_LastLineWithoutNewline_IsRead()
    {
        // Arrange
        using var stream = new MemoryStream("""{"isError":false,"text":"{}"}"""u8.ToArray());

        // Act
        var read = await AgentPipe.ReadAsync(stream, AgentJsonContext.Default.AgentToolResult, CancellationToken.None);

        // Assert
        await Assert.That(read).IsEqualTo(new AgentToolResult(false, "{}"));
    }

    [Test]
    public async Task ReadAsync_ClosedWithoutAMessage_ReturnsNull()
    {
        // Arrange
        using var stream = new MemoryStream();

        // Act
        var read = await AgentPipe.ReadAsync(stream, AgentJsonContext.Default.AgentToolResult, CancellationToken.None);

        // Assert
        await Assert.That(read).IsNull();
    }

    [Test]
    [Arguments("not json\n")]
    [Arguments("null\n")]
    [Arguments("{\"isError\":false}\n")]
    public async Task ReadAsync_MalformedMessage_Throws(string text)
    {
        // Arrange
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));

        // Act & Assert
        await Assert.That(() => AgentPipe.ReadAsync(stream, AgentJsonContext.Default.AgentToolResult, CancellationToken.None))
            .Throws<InvalidDataException>();
    }

    [Test]
    public async Task ReadAsync_MessageOverTheLimit_ThrowsBeforeReadingItAll()
    {
        // Arrange
        using var stream = new MemoryStream(new byte[AgentPipe.MaximumMessageBytes + 10_000]);

        // Act & Assert
        await Assert.That(() => AgentPipe.ReadAsync(stream, AgentJsonContext.Default.AgentToolResult, CancellationToken.None))
            .Throws<InvalidDataException>();
        await Assert.That(stream.Position).IsLessThan(stream.Length);
    }

    [Test]
    public async Task Name_WithoutOverride_IsTheAppsPipe()
    {
        // Act
        var name = Environment.GetEnvironmentVariable(AgentPipe.NameVariable) is null ? AgentPipe.Name : AgentPipe.DefaultName;

        // Assert
        await Assert.That(name).IsEqualTo("BangerClips.Agent");
    }
}
