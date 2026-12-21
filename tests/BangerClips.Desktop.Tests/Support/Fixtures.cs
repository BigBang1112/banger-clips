namespace BangerClips.Desktop.Tests.Support;

public static class Fixtures
{
    /// <summary>4.022 s of 320×180 H.264 and AAC, with a keyframe every second.</summary>
    public static string Sample { get; } = Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample.mp4");

    /// <summary>20 s of 480×270 H.264 and AAC with a keyframe every 2 s, long enough to cancel an export mid-way.</summary>
    public static string Long { get; } = Path.Combine(AppContext.BaseDirectory, "Fixtures", "long.mp4");

    /// <summary>
    /// A nested folder for cleanup: a clip opening with 2.5 s of black silence, one ending in 3 s of frozen silence,
    /// one without inactive footage, a damaged .mp4, and a text file.
    /// </summary>
    public static string Clips { get; } = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Clips");
}
