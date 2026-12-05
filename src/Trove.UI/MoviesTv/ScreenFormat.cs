using System.Globalization;
using Trove.Core.MoviesTv;
using Trove.UI.BoardGames;

namespace Trove.UI.MoviesTv;

/// <summary>A movie's or a show's facts the way the board says them: "1999 · 2 hr 16 min", "2022 · Apple TV+ · Running".</summary>
public static class ScreenFormat
{
    public static string? Runtime(int? minutes) => GameFormat.Minutes(minutes);

    public static string Day(DateOnly day) => day.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

    /// <summary>The line under a movie's title on the board: year and length. Its page adds who directed it.</summary>
    public static string Facts(Movie movie) => Join(Year(movie.Year), Runtime(movie.RuntimeMinutes));

    /// <summary>The line under a show's title: the year it started, where it airs and whether it's still running.</summary>
    public static string Facts(Show show) => Join(Year(show.Year), show.Network, Status(show.Status));

    public static string Facts(MovieMatch match) =>
        Join(Year(match.Year), match.Directors is { Length: > 0 } d ? "Directed by " + d : null, Runtime(match.RuntimeMinutes));

    public static string Facts(ShowMatch match) => Join(Year(match.Year), match.Network, Status(match.Status));

    /// <summary>"Directed by Denis Villeneuve", or null.</summary>
    public static string? DirectedBy(Movie movie) => string.IsNullOrWhiteSpace(movie.Directors) ? null : "Directed by " + movie.Directors;

    /// <summary>TVmaze's status in the board's words: Running and Ended as they are, its two less clear words plainer.</summary>
    public static string? Status(string? status) => status switch
    {
        null or "" => null,
        "To Be Determined" => "Future unclear",
        "In Development" => "Not out yet",
        _ => status,
    };

    /// <summary>"E4 · Mar 3, 2025 · 52 min" under an episode's name.</summary>
    public static string EpisodeFacts(Episode episode) =>
        Join(episode.AirDate is { } aired ? Day(aired) : null, Runtime(episode.RuntimeMinutes));

    public static string? Year(int? year) => year?.ToString(CultureInfo.InvariantCulture);

    /// <summary>How long ago the episode list was read, for the show's page: "today", "3 days ago".</summary>
    public static string Checked(DateTimeOffset when, DateTimeOffset now)
    {
        var days = (int)Math.Floor((now - when).TotalDays);
        return days switch
        {
            < 1 => "today",
            1 => "yesterday",
            < 60 => $"{days} days ago",
            _ => "on " + Day(DateOnly.FromDateTime(when.LocalDateTime)),
        };
    }

    private static string Join(params string?[] parts) => string.Join(" · ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));
}
