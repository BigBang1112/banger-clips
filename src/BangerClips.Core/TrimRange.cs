namespace BangerClips.Core;

public sealed record TrimRange
{
    public TrimRange(long startMilliseconds, long endMilliseconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(startMilliseconds);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(endMilliseconds, startMilliseconds);

        StartMilliseconds = startMilliseconds;
        EndMilliseconds = endMilliseconds;
    }

    public long StartMilliseconds { get; }
    public long EndMilliseconds { get; }
    public long DurationMilliseconds => EndMilliseconds - StartMilliseconds;

    public bool FitsWithin(long clipDurationMilliseconds) => EndMilliseconds <= clipDurationMilliseconds;
}
