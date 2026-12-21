using System.Globalization;

namespace BangerClips.Desktop.Ffmpeg;

internal static class FfmpegProgress
{
    private const string OutTimeKey = "out_time_us=";

    /// <summary>Reads how far into the output FFmpeg is from one line of <c>-progress</c> output.</summary>
    public static bool TryParseOutTime(string? line, out TimeSpan written)
    {
        written = TimeSpan.Zero;
        if (line is null || !line.StartsWith(OutTimeKey, StringComparison.Ordinal) ||
            !long.TryParse(line.AsSpan(OutTimeKey.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var microseconds))
        {
            return false;
        }

        written = TimeSpan.FromMicroseconds(microseconds);
        return true;
    }
}
