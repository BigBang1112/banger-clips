namespace BangerClips.Core.Media;

/// <summary>Where the detection filters found black, frozen, or silent footage, in clip time.</summary>
public sealed record ActivityScan(
    IReadOnlyList<MediaInterval> Black,
    IReadOnlyList<MediaInterval> Frozen,
    IReadOnlyList<MediaInterval> Silent)
{
    public static ActivityScan Empty { get; } = new([], [], []);

    public ActivityScan Combine(ActivityScan other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return new ActivityScan([.. Black, .. other.Black], [.. Frozen, .. other.Frozen], [.. Silent, .. other.Silent]);
    }
}
