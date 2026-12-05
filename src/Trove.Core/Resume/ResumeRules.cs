using System.Globalization;

namespace Trove.Core.Resume;

/// <summary>A spot this browser kept for itself, such as the player's own copy for a video.</summary>
/// <param name="At">When it was taken; <see cref="DateTimeOffset.UnixEpoch"/> for one saved before spots had a time.</param>
/// <param name="Saved">CORA took this very spot. When CORA has none now, it was cleared on purpose (the video finished
/// or moved to Done somewhere), so this copy is stale and isn't offered or sent back.</param>
public sealed record LocalSpot(decimal Value, DateTimeOffset At, bool Saved = false);

/// <summary>Where to pick up, and whether this browser's own spot should go to CORA because CORA's is older or missing.</summary>
public sealed record ResumeChoice(decimal Value, DateTimeOffset At, string? Device, bool FromServer, bool PushLocal);

/// <summary>How resume points are chosen, checked and labelled.</summary>
public static class ResumeRules
{
    /// <summary>The longest a point can be in seconds: 200 days, the module's own limit.</summary>
    public const decimal MaxSeconds = 24 * 3600 * 200;

    public const decimal MaxPage = 100_000;

    /// <summary>The device labels the app sends.</summary>
    public const string Phone = "phone";

    public const string DesktopWindow = "desktop window";

    public const string Browser = "browser";

    /// <summary>The newer of two points; on a tie, the first.</summary>
    public static ResumePoint? Newest(ResumePoint? first, ResumePoint? second) =>
        (first, second) switch
        {
            (null, _) => second,
            (_, null) => first,
            _ => second.At > first.At ? second : first,
        };

    /// <summary>
    /// Newest wins between CORA's point and this browser's own. A local spot that's newer than CORA's is pushed, so a
    /// save that failed earlier reaches CORA on the next open. With nothing in CORA, only a local spot CORA never took
    /// is pushed: one CORA took and no longer has was cleared on purpose. On a tie CORA's stands.
    /// </summary>
    public static ResumeChoice? Choose(ResumePoint? server, LocalSpot? local)
    {
        if (local is { Value: > 0 } mine && (server is null ? !mine.Saved : mine.At > server.At))
        {
            return new ResumeChoice(mine.Value, mine.At, null, FromServer: false, PushLocal: true);
        }

        return server is { Value: > 0 } kept ? new ResumeChoice(kept.Value, kept.At, kept.Device, FromServer: true, PushLocal: false) : null;
    }

    /// <summary>
    /// The label this device sends: the Trove desktop window says so in its user agent; a phone has a mobile user agent
    /// or a narrow touch screen; anything else is a browser.
    /// </summary>
    public static string DeviceLabel(bool desktopWindow, bool mobileAgent, bool narrowTouch) =>
        desktopWindow ? DesktopWindow : mobileAgent || narrowTouch ? Phone : Browser;

    /// <summary>Why a value can't be saved, or null when it can. The same limits as the module's.</summary>
    public static string? Problem(ResumeUnit unit, decimal value)
    {
        if (decimal.Round(value, 2) != value)
        {
            return "Use at most two decimals.";
        }

        return unit switch
        {
            ResumeUnit.Seconds when value is < 0 or > MaxSeconds => "That time is longer than Trove keeps.",
            ResumeUnit.Percent when value is < 0 or > 100 => "A percent is between 0 and 100.",
            ResumeUnit.Page when value is < 1 or > MaxPage => "A page is between 1 and 100,000.",
            _ => null,
        };
    }

    /// <summary>"h:mm" (such as 4:12) as seconds; null when it isn't one.</summary>
    public static decimal? ParseHoursMinutes(string? text)
    {
        var parts = (text ?? "").Trim().Split(':');
        if (parts.Length != 2
            || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var hours)
            || parts[1].Length != 2
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minutes)
            || minutes > 59)
        {
            return null;
        }

        return (hours * 60m + minutes) * 60m;
    }
}

/// <summary>Resume points the way the app says them.</summary>
public static class ResumeFormat
{
    /// <summary>A video's spot as a clock: "4:05", "1:02:10".</summary>
    public static string Clock(decimal seconds)
    {
        var length = TimeSpan.FromSeconds((double)decimal.Floor(seconds));
        return length.TotalHours >= 1
            ? $"{(int)length.TotalHours}:{length.Minutes:00}:{length.Seconds:00}"
            : $"{length.Minutes}:{length.Seconds:00}";
    }

    /// <summary>Audiobook time as h:mm: "4:12", "0:45".</summary>
    public static string HoursMinutes(decimal seconds)
    {
        var minutes = (long)decimal.Floor(seconds / 60);
        return $"{minutes / 60}:{minutes % 60:00}";
    }

    /// <summary>"38%", "37.5%".</summary>
    public static string Percent(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture) + "%";

    /// <summary>A book's spot: "Page 112 of 380" (or "Page 112" when its length isn't known or the page is past it), "38%", "4:12 in".</summary>
    public static string Book(ResumeUnit unit, decimal value, int? pages = null) => unit switch
    {
        ResumeUnit.Page => pages is { } total && total > 0 && value <= total
            ? $"Page {value.ToString("#,0.##", CultureInfo.InvariantCulture)} of {total.ToString("#,0", CultureInfo.InvariantCulture)}"
            : $"Page {value.ToString("#,0.##", CultureInfo.InvariantCulture)}",
        ResumeUnit.Percent => Percent(value),
        _ => $"{HoursMinutes(value)} in",
    };

    /// <summary>An article's spot: "45% read".</summary>
    public static string Article(decimal percent) => $"{Percent(percent)} read";

    /// <summary>
    /// Where a point came from, for "Pick up at 1:02:10 · from your phone". Null when it came from this same kind of
    /// device, or doesn't say, since then the words add nothing.
    /// </summary>
    public static string? From(string? device, string? thisDevice) =>
        string.IsNullOrWhiteSpace(device) || string.Equals(device, thisDevice, StringComparison.OrdinalIgnoreCase)
            ? null
            : device switch
            {
                ResumeRules.Phone => "from your phone",
                ResumeRules.DesktopWindow => "from the desktop window",
                ResumeRules.Browser => "from a browser",
                _ => $"from {device}",
            };
}
