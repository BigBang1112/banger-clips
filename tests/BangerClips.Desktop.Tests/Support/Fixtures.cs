namespace BangerClips.Desktop.Tests.Support;

public static class Fixtures
{
    /// <summary>4.022 s of 320×180 H.264 and AAC, with a keyframe every second.</summary>
    public static string Sample { get; } = Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample.mp4");
}
