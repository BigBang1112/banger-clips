namespace BangerClips.Core.Media;

/// <summary>A stretch of a clip, in milliseconds from its start.</summary>
public readonly record struct MediaInterval(long StartMilliseconds, long EndMilliseconds)
{
    public long DurationMilliseconds => EndMilliseconds - StartMilliseconds;
}
