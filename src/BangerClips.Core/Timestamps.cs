using System.Globalization;

namespace BangerClips.Core;

public static class Timestamps
{
    public static string ToSecondsArgument(long milliseconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(milliseconds);
        return (milliseconds / 1000m).ToString("0.000", CultureInfo.InvariantCulture);
    }

    public static string Format(long milliseconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(milliseconds);
        var time = TimeSpan.FromMilliseconds(milliseconds);
        return time.TotalHours >= 1
            ? time.ToString(@"h\:mm\:ss\.fff", CultureInfo.InvariantCulture)
            : time.ToString(@"m\:ss\.fff", CultureInfo.InvariantCulture);
    }

    /// <summary>Reads seconds (<c>75.5</c>), minutes and seconds (<c>1:15.5</c>), or hours too (<c>0:01:15.5</c>).</summary>
    public static bool TryParse(string? text, out long milliseconds)
    {
        milliseconds = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Trim().Split(':');
        if (parts.Length > 3)
        {
            return false;
        }

        if (!decimal.TryParse(parts[^1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds) ||
            (parts.Length > 1 && seconds >= 60))
        {
            return false;
        }

        decimal total = seconds;
        var multiplier = 60m;
        for (var index = parts.Length - 2; index >= 0; index--)
        {
            if (!int.TryParse(parts[index], NumberStyles.None, CultureInfo.InvariantCulture, out var unit) ||
                (index > 0 && unit >= 60))
            {
                return false;
            }

            total += unit * multiplier;
            multiplier *= 60;
        }

        milliseconds = (long)decimal.Round(total * 1000, MidpointRounding.AwayFromZero);
        return true;
    }
}
