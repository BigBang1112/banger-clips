namespace BangerClips.Core.Exports;

/// <summary>Bitrates for an encode that has to fit a file size.</summary>
/// <param name="VideoBitrate">Bits per second the video may average.</param>
/// <param name="AudioBitrate">Bits per second for each audio stream.</param>
public sealed record SizeBudget(long VideoBitrate, long AudioBitrate)
{
    /// <summary>Video below this rate is unwatchable at any resolution, so such a limit is reported instead.</summary>
    public const long MinimumVideoBitrate = 16_000;

    // The container index, headers, and interleaving add about 1% to MP4 and Matroska files; the fixed part covers
    // headers that don't grow with the duration and matter for small limits.
    private const double ContainerReserve = 0.02;
    private const long FixedReserveBytes = 4_096;

    /// <param name="videoScale">
    /// How much of the computed video rate to use: 1 on the first attempt, less after an attempt came out too large.
    /// </param>
    /// <returns>The bitrates, or null when the limit leaves too little for the video.</returns>
    public static SizeBudget? For(long maximumBytes, long durationMilliseconds, int audioStreams, double videoScale)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(durationMilliseconds);
        ArgumentOutOfRangeException.ThrowIfNegative(audioStreams);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(videoScale);

        var usableBytes = (maximumBytes * (1 - ContainerReserve)) - FixedReserveBytes;
        var totalBitrate = usableBytes * 8 / (durationMilliseconds / 1000d);
        var audioBitrate = audioStreams == 0 ? 0 : AudioBitrateFor(totalBitrate / audioStreams);
        var videoBitrate = (long)((totalBitrate - (audioBitrate * audioStreams)) * videoScale);
        return videoBitrate < MinimumVideoBitrate ? null : new SizeBudget(videoBitrate, audioBitrate);
    }

    /// <summary>The smallest limit that leaves <see cref="MinimumVideoBitrate"/> for the video, for error messages.</summary>
    public static long SmallestFittingBytes(long durationMilliseconds, int audioStreams)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(durationMilliseconds);
        var bits = (MinimumVideoBitrate + (audioStreams * AudioBitrateFor(0))) * (durationMilliseconds / 1000d);
        return (long)Math.Ceiling(((bits / 8) + FixedReserveBytes) / (1 - ContainerReserve));
    }

    // AAC stays transparent for most listeners from about 128 kbit/s; tighter limits give the bits to the video, down
    // to a rate that still keeps speech clear.
    private static long AudioBitrateFor(double totalBitratePerStream) => totalBitratePerStream switch
    {
        >= 1_500_000 => 160_000,
        >= 800_000 => 128_000,
        >= 300_000 => 96_000,
        >= 120_000 => 64_000,
        _ => 32_000
    };
}
