using System.Globalization;
using System.Text.Json;
using BangerClips.Core.Media;

namespace BangerClips.Core.Tests.Support;

/// <summary>Writes ffprobe's JSON for a probe, so tests can script what a runner reads back.</summary>
internal static class ProbeJson
{
    public static string For(long durationMilliseconds, params MediaStreamInfo[] streams) => Sized(durationMilliseconds, null, streams);

    public static string Sized(long durationMilliseconds, long? sizeBytes, params MediaStreamInfo[] streams) => JsonSerializer.Serialize(new
    {
        streams = streams.Select(stream => new Dictionary<string, object?>
        {
            ["index"] = stream.Index,
            ["codec_type"] = stream.CodecType,
            ["codec_name"] = stream.CodecName,
            ["width"] = stream.Width,
            ["height"] = stream.Height,
            ["avg_frame_rate"] = stream.FrameRate is { } rate ? $"{rate.ToString(CultureInfo.InvariantCulture)}/1" : "0/0",
            ["disposition"] = new { attached_pic = stream.IsAttachedPicture ? 1 : 0 }
        }),
        format = new
        {
            format_name = "mov,mp4,m4a,3gp,3g2,mj2",
            duration = (durationMilliseconds / 1000m).ToString("0.000000", CultureInfo.InvariantCulture),
            size = sizeBytes?.ToString(CultureInfo.InvariantCulture)
        }
    });

    public static string Packets(params (decimal Time, bool Key)[] packets) => JsonSerializer.Serialize(new
    {
        packets = packets.Select(packet => new
        {
            pts_time = packet.Time.ToString("0.000000", CultureInfo.InvariantCulture),
            flags = packet.Key ? "K__" : "___"
        })
    });
}
