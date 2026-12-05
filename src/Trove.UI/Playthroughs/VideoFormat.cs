using System.Globalization;

namespace Trove.UI.Playthroughs;

/// <summary>Lengths, views and dates the way YouTube shows them on a video card.</summary>
public static class VideoFormat
{
    /// <summary>A spot in a video as a clock, the way YouTube shows it: 6:12:11, 45:12. For where to pick up.</summary>
    public static string Length(TimeSpan length) => length.TotalHours >= 1
        ? $"{(int)length.TotalHours}:{length.Minutes:00}:{length.Seconds:00}"
        : $"{length.Minutes}:{length.Seconds:00}";

    /// <summary>
    /// How long a video runs, in hours and minutes: 36h 20m, 45m. A full playthrough runs for dozens of hours, and as a
    /// clock (36:20:00) that reads like a time of day.
    /// </summary>
    /// <remarks>A video whose length isn't known yet (a premiere, or a sync that got no details) comes back empty.</remarks>
    public static string Duration(TimeSpan length)
    {
        if (length <= TimeSpan.Zero)
        {
            return "";
        }

        var minutes = (int)Math.Round(length.TotalMinutes, MidpointRounding.AwayFromZero);
        return minutes switch
        {
            < 1 => "1m",
            < 60 => $"{minutes}m",
            _ when minutes % 60 == 0 => $"{minutes / 60}h",
            _ => $"{minutes / 60}h {minutes % 60}m",
        };
    }

    public static string Views(long? views) => views switch
    {
        null => "",
        1 => "1 view",
        < 1_000 => $"{views} views",
        < 1_000_000 => $"{Short(views.Value / 1_000d)}K views",
        < 1_000_000_000 => $"{Short(views.Value / 1_000_000d)}M views",
        _ => $"{Short(views.Value / 1_000_000_000d)}B views",
    };

    public static string Ago(DateTimeOffset when, DateTimeOffset now)
    {
        var days = (now - when).TotalDays;
        return days switch
        {
            < 1 => "today",
            < 2 => "1 day ago",
            < 7 => $"{(int)days} days ago",
            < 14 => "1 week ago",
            < 30 => $"{(int)(days / 7)} weeks ago",
            < 60 => "1 month ago",
            < 365 => $"{(int)(days / 30)} months ago",
            < 730 => "1 year ago",
            _ => $"{(int)(days / 365)} years ago",
        };
    }

    public static string Day(DateOnly day) => day.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

    public static string Stars(decimal rating) => rating.ToString("0.##", CultureInfo.InvariantCulture);

    // YouTube shows one decimal under 10 (1.2M) and none above (12M).
    private static string Short(double value) =>
        (value < 10 ? Math.Floor(value * 10) / 10 : Math.Floor(value)).ToString("0.#", CultureInfo.InvariantCulture);
}
