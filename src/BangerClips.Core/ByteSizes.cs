using System.Globalization;

namespace BangerClips.Core;

public static class ByteSizes
{
    private const long Kibibyte = 1L << 10;
    private const long Mebibyte = 1L << 20;
    private const long Gibibyte = 1L << 30;

    public static string Format(long bytes) => bytes switch
    {
        >= Gibibyte => string.Create(CultureInfo.InvariantCulture, $"{bytes / (double)Gibibyte:0.00} GiB"),
        >= Mebibyte => string.Create(CultureInfo.InvariantCulture, $"{bytes / (double)Mebibyte:0.0} MiB"),
        >= Kibibyte => string.Create(CultureInfo.InvariantCulture, $"{bytes / (double)Kibibyte:0} KiB"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{bytes} bytes")
    };

    /// <summary>Converts a size limit in megabytes (10⁶ bytes) or mebibytes (2²⁰ bytes) to whole bytes, rounding down.</summary>
    public static long FromMegabytes(decimal amount, bool binary)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        var bytes = decimal.Floor(amount * (binary ? Mebibyte : 1_000_000));
        return bytes >= long.MaxValue ? long.MaxValue : Math.Max(1, (long)bytes);
    }
}
