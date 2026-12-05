namespace Trove.Core.MoviesTv;

/// <summary>Where you are in a show: episode codes, what's watched, what's next and the line the board shows.</summary>
public static class ShowProgress
{
    /// <summary>TVmaze's word for a show that won't have more episodes.</summary>
    public const string Ended = "Ended";

    /// <summary>"S2 E4".</summary>
    public static string Code(int season, int number) => $"S{season} E{number}";

    public static string Code(this EpisodeRef episode) => Code(episode.Season, episode.Number);

    public static string Code(this Episode episode) => Code(episode.Season, episode.Number);

    public static EpisodeRef Ref(this Episode episode) => new(episode.Season, episode.Number);

    /// <summary>Whether <paramref name="episode"/> comes at or before the last one watched.</summary>
    public static bool IsWatched(this Episode episode, EpisodeRef? watchedThrough) =>
        watchedThrough is { } through && Compare(episode.Season, episode.Number, through) <= 0;

    /// <summary>Whether this is the last episode watched.</summary>
    public static bool IsWatchedThrough(this Episode episode, EpisodeRef? watchedThrough) =>
        watchedThrough is { } through && through.Season == episode.Season && through.Number == episode.Number;

    /// <summary>
    /// Whether the episode is out by <paramref name="today"/>. One with no air date hasn't been announced; TVmaze gives
    /// every aired episode a date.
    /// </summary>
    public static bool HasAired(this Episode episode, DateOnly today) => episode.AirDate is { } aired && aired <= today;

    public static bool HasEnded(this Show show) => string.Equals(show.Status, Ended, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The episode the row's main button marks watched: the next one, once it has aired. Null when caught up, when the
    /// next one isn't out yet, or for a skipped show.
    /// </summary>
    public static Episode? NextToWatch(this Show show, DateOnly today) =>
        show.State != ScreenState.Skipped && show.NextEpisode is { } next && next.HasAired(today) ? next : null;

    /// <summary>Every episode watched, of a list with any in it.</summary>
    public static bool IsCaughtUp(this Show show) => show.EpisodeCount > 0 && show.NextEpisode is null;

    /// <summary>"12 of 40 watched", or null for a show with no episode list.</summary>
    public static string? WatchedLine(this Show show) =>
        show.EpisodeCount == 0 ? null : $"{show.WatchedCount} of {show.EpisodeCount} watched";

    /// <summary>
    /// What the board says about a show's episodes: what's next, that you're caught up (more may come), that it's
    /// finished (it ended and you've seen it all), or that it has no list (typed in, or TVmaze wasn't reachable).
    /// </summary>
    public static ShowStatusLine Line(this Show show, DateOnly today)
    {
        if (show.EpisodeCount == 0)
        {
            return new ShowStatusLine(ShowStatusKind.NoEpisodes, show.TvmazeId is null ? "No episode list" : "Episodes not loaded yet", null, null);
        }

        var watched = show.WatchedLine();
        if (show.NextEpisode is not { } next)
        {
            return show.HasEnded()
                ? new ShowStatusLine(ShowStatusKind.Finished, "Finished", null, watched)
                : new ShowStatusLine(ShowStatusKind.CaughtUp, "Caught up", null, watched);
        }

        return next.HasAired(today)
            ? new ShowStatusLine(ShowStatusKind.Next, $"Next: {next.Code()}", Blank(next.Name), watched)
            : new ShowStatusLine(ShowStatusKind.Upcoming, $"Caught up · {next.Code()} {AirsLine(next)}", Blank(next.Name), watched);
    }

    /// <summary>"airs Mar 3, 2027", or "not announced yet" for an episode with no date.</summary>
    public static string AirsLine(Episode episode) =>
        episode.AirDate is { } day ? "airs " + day.ToString("MMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture) : "not announced yet";

    /// <summary>The whole line as one sentence, such as "Next: S2 E4 · Hello, Ms. Cobel · 12 of 40 watched".</summary>
    public static string Text(this ShowStatusLine line) =>
        string.Join(" · ", new[] { line.Lead, line.EpisodeName, line.Watched }.Where(part => !string.IsNullOrWhiteSpace(part)));

    /// <summary>The episode before <paramref name="episode"/> in the list, or null for the first.</summary>
    public static EpisodeRef? Before(IReadOnlyList<Episode> episodes, EpisodeRef episode)
    {
        Episode? previous = null;
        foreach (var each in episodes)
        {
            if (each.Season == episode.Season && each.Number == episode.Number)
            {
                return previous?.Ref();
            }

            previous = each;
        }

        return null;
    }

    /// <summary>The list as seasons, each with its episodes in order.</summary>
    public static IReadOnlyList<Season> Seasons(IReadOnlyList<Episode> episodes) =>
        [.. episodes.GroupBy(e => e.Season).OrderBy(g => g.Key).Select(g => new Season(g.Key, [.. g.OrderBy(e => e.Number)]))];

    /// <summary>How much of a fraction to fill, 0 to 100, for a progress bar.</summary>
    public static int Percent(this Show show) =>
        show.EpisodeCount == 0 ? 0 : (int)Math.Round(100.0 * Math.Clamp(show.WatchedCount, 0, show.EpisodeCount) / show.EpisodeCount);

    private static int Compare(int season, int number, EpisodeRef other) =>
        season != other.Season ? season.CompareTo(other.Season) : number.CompareTo(other.Number);

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

public enum ShowStatusKind { Next, Upcoming, CaughtUp, Finished, NoEpisodes }

/// <param name="Lead">"Next: S2 E4", "Caught up" or "Finished".</param>
/// <param name="EpisodeName">The next episode's name, when there's one to name.</param>
/// <param name="Watched">"12 of 40 watched", when there's a list.</param>
public sealed record ShowStatusLine(ShowStatusKind Kind, string Lead, string? EpisodeName, string? Watched);

public sealed record Season(int Number, IReadOnlyList<Episode> Episodes)
{
    public int WatchedCount(EpisodeRef? watchedThrough) => Episodes.Count(e => e.IsWatched(watchedThrough));
}
