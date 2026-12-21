using System.Globalization;
using System.Text.Json;

namespace BangerClips.Core.Media;

/// <param name="StartSeconds">
/// The container's first timestamp. Packet times are absolute, while seeking with <c>-ss</c> counts from this point.
/// </param>
public sealed record MediaProbe(
    string FormatName,
    long DurationMilliseconds,
    long? SizeBytes,
    IReadOnlyList<MediaStreamInfo> Streams,
    decimal StartSeconds = 0)
{
    public bool HasVideo => Streams.Any(stream => stream.IsVideo);

    public bool HasAudio => Streams.Any(stream => stream.IsAudio);

    public MediaStreamInfo? MainVideo => Streams.FirstOrDefault(stream => stream.IsVideo);

    public IEnumerable<MediaStreamInfo> VideoStreams => Streams.Where(stream => stream.IsVideo);

    public IEnumerable<MediaStreamInfo> AudioStreams => Streams.Where(stream => stream.IsAudio);

    /// <summary>Reads the output of <c>ffprobe -print_format json -show_format -show_streams</c>.</summary>
    /// <exception cref="InvalidDataException">The output has no format or no usable duration.</exception>
    public static MediaProbe Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        using var document = ParseDocument(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("format", out var format) ||
            format.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("The probe found no media container.");
        }

        var duration = ReadDecimal(format, "duration") ??
            throw new InvalidDataException("The probe could not read the media duration.");

        var streams = new List<MediaStreamInfo>();
        if (root.TryGetProperty("streams", out var streamArray) && streamArray.ValueKind == JsonValueKind.Array)
        {
            foreach (var stream in streamArray.EnumerateArray())
            {
                streams.Add(new MediaStreamInfo(
                    ReadInt(stream, "index") ?? streams.Count,
                    ReadString(stream, "codec_type") ?? "unknown",
                    ReadString(stream, "codec_name"),
                    ReadInt(stream, "width"),
                    ReadInt(stream, "height"),
                    ReadRate(stream, "avg_frame_rate") ?? ReadRate(stream, "r_frame_rate"),
                    stream.TryGetProperty("disposition", out var disposition) &&
                        disposition.ValueKind == JsonValueKind.Object &&
                        ReadInt(disposition, "attached_pic") == 1));
            }
        }

        return new MediaProbe(
            ReadString(format, "format_name") ?? "unknown",
            (long)decimal.Round(duration * 1000, MidpointRounding.AwayFromZero),
            (long?)ReadDecimal(format, "size"),
            streams,
            ReadSignedDecimal(format, "start_time") ?? 0);
    }

    private static JsonDocument ParseDocument(string json)
    {
        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The probe output is not valid JSON.", exception);
        }
    }

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static int? ReadInt(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt32(out var number)
            ? number
            : null;

    // ffprobe writes durations and sizes as strings, such as "12.345000".
    private static decimal? ReadDecimal(JsonElement element, string name) =>
        ReadSignedDecimal(element, name) is >= 0 and var number ? number : null;

    // Start times can be negative, such as when FFmpeg 5 counts an audio encoder's delay before zero.
    private static decimal? ReadSignedDecimal(JsonElement element, string name) =>
        ReadString(element, name) is { } text &&
        decimal.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;

    // Rates are fractions such as "30000/1001"; "0/0" means the stream has no fixed rate.
    private static double? ReadRate(JsonElement element, string name)
    {
        var parts = ReadString(element, name)?.Split('/');
        return parts is [var numerator, var denominator] &&
            long.TryParse(numerator, NumberStyles.None, CultureInfo.InvariantCulture, out var top) &&
            long.TryParse(denominator, NumberStyles.None, CultureInfo.InvariantCulture, out var bottom) &&
            top > 0 && bottom > 0
                ? (double)top / bottom
                : null;
    }
}
