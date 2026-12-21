using System.Globalization;
using System.Text.Json;

namespace BangerClips.Core.Media;

public static class KeyframeProbe
{
    // ffprobe prints times with six decimals, so a keyframe at the start can read a microsecond after it.
    private const decimal Tolerance = 0.0005m;

    /// <summary>
    /// Finds the last keyframe at or before <paramref name="absoluteSeconds"/> in the output of
    /// <c>ffprobe -show_entries packet=pts_time,flags -print_format json</c>.
    /// </summary>
    /// <returns>The keyframe's absolute time, or null when the packets hold none that early.</returns>
    /// <exception cref="InvalidDataException">The output is not ffprobe's packet list.</exception>
    public static decimal? LastAtOrBefore(string json, decimal absoluteSeconds)
    {
        ArgumentNullException.ThrowIfNull(json);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The keyframe probe output is not valid JSON.", exception);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("The keyframe probe output is not a packet list.");
            }

            // ffprobe leaves the list out when the interval holds no packets.
            if (!document.RootElement.TryGetProperty("packets", out var packets))
            {
                return null;
            }

            if (packets.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidDataException("The keyframe probe output is not a packet list.");
            }

            decimal? last = null;
            foreach (var packet in packets.EnumerateArray())
            {
                if (packet.ValueKind == JsonValueKind.Object &&
                    packet.TryGetProperty("flags", out var flags) && flags.ValueKind == JsonValueKind.String &&
                    flags.GetString()!.StartsWith('K') &&
                    packet.TryGetProperty("pts_time", out var time) && time.ValueKind == JsonValueKind.String &&
                    decimal.TryParse(time.GetString(), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var seconds) &&
                    seconds <= absoluteSeconds + Tolerance &&
                    (last is null || seconds > last))
                {
                    last = seconds;
                }
            }

            return last;
        }
    }
}
