using System.Globalization;
using System.Text.Json;

namespace BangerClips.Core.Media;

public sealed record MediaProbe(
    string FormatName,
    long DurationMilliseconds,
    long? SizeBytes,
    IReadOnlyList<MediaStreamInfo> Streams)
{
    public bool HasVideo => Streams.Any(stream => stream.CodecType == "video");

    public bool HasAudio => Streams.Any(stream => stream.CodecType == "audio");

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
                    ReadInt(stream, "height")));
            }
        }

        return new MediaProbe(
            ReadString(format, "format_name") ?? "unknown",
            (long)decimal.Round(duration * 1000, MidpointRounding.AwayFromZero),
            (long?)ReadDecimal(format, "size"),
            streams);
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
        ReadString(element, name) is { } text &&
        decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) &&
        number >= 0
            ? number
            : null;
}
