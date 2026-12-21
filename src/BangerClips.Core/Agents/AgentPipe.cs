using System.Buffers;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace BangerClips.Core.Agents;

/// <summary>
/// The channel between the MCP companion and the desktop app: one JSON request and one JSON response per connection,
/// each on its own line.
/// </summary>
public static class AgentPipe
{
    public const string DefaultName = "BangerClips.Agent";

    /// <summary>Names another pipe, so tests don't reach a running app.</summary>
    public const string NameVariable = "BANGERCLIPS_AGENT_PIPE";

    public const int MaximumMessageBytes = 1 << 20;

    public static string Name =>
        Environment.GetEnvironmentVariable(NameVariable) is { Length: > 0 } name ? name : DefaultName;

    public static async Task WriteAsync<T>(Stream stream, T value, JsonTypeInfo<T> typeInfo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var line = JsonSerializer.SerializeToUtf8Bytes(value, typeInfo);
        if (line.Length > MaximumMessageBytes)
        {
            throw new InvalidDataException("The message is too large for the agent pipe.");
        }

        await stream.WriteAsync(line, cancellationToken);
        await stream.WriteAsync("\n"u8.ToArray(), cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    /// <returns>The message, or <see langword="null"/> when the other end closed without sending one.</returns>
    /// <exception cref="InvalidDataException">The message is too large or not valid JSON for <typeparamref name="T"/>.</exception>
    public static async Task<T?> ReadAsync<T>(Stream stream, JsonTypeInfo<T> typeInfo, CancellationToken cancellationToken)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(stream);
        var line = new ArrayBufferWriter<byte>();
        var buffer = new byte[4096];
        while (true)
        {
            var read = await stream.ReadAsync(buffer, cancellationToken);
            if (read == 0)
            {
                if (line.WrittenCount == 0)
                {
                    return null;
                }

                break;
            }

            var newline = Array.IndexOf(buffer, (byte)'\n', 0, read);
            line.Write(buffer.AsSpan(0, newline < 0 ? read : newline));
            if (line.WrittenCount > MaximumMessageBytes)
            {
                throw new InvalidDataException("The message is too large for the agent pipe.");
            }

            if (newline >= 0)
            {
                break;
            }
        }

        try
        {
            return JsonSerializer.Deserialize(line.WrittenSpan, typeInfo) ??
                throw new InvalidDataException("The agent pipe received an empty message.");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The agent pipe received a malformed message.", exception);
        }
    }
}
