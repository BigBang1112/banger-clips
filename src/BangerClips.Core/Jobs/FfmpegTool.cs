using System.Text.Json.Serialization;

namespace BangerClips.Core.Jobs;

[JsonConverter(typeof(JsonStringEnumConverter<FfmpegTool>))]
public enum FfmpegTool
{
    Ffmpeg,
    Ffprobe
}
