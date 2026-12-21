using BangerClips.Core.Jobs;

namespace BangerClips.Desktop.Ffmpeg;

internal sealed record FfmpegTools(string FfmpegPath, string FfprobePath)
{
    public static FfmpegTools Bundled { get; } = InDirectory(Path.Combine(AppContext.BaseDirectory, "ffmpeg"));

    public bool Exist => File.Exists(FfmpegPath) && File.Exists(FfprobePath);

    public static FfmpegTools InDirectory(string directory)
    {
        var extension = OperatingSystem.IsWindows() ? ".exe" : string.Empty;
        return new FfmpegTools(Path.Combine(directory, "ffmpeg" + extension), Path.Combine(directory, "ffprobe" + extension));
    }

    public string PathFor(FfmpegTool tool) => tool switch
    {
        FfmpegTool.Ffmpeg => FfmpegPath,
        FfmpegTool.Ffprobe => FfprobePath,
        _ => throw new ArgumentOutOfRangeException(nameof(tool), tool, null)
    };
}
