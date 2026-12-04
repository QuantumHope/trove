using Trove.Core.MoviesTv;
using Trove.UI.MoviesTv;

namespace Trove.Tests;

public sealed class MoviesTvRuleTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);

    private static Show Show(EpisodeRef? through, Episode? next, int count, int watched, string? status = "Running", ScreenState state = ScreenState.InProgress, int? tvmaze = 1) =>
        new("s", "Show", 2020, null, status, null, tvmaze, null, false, state, null, through, next, count, watched, DateTimeOffset.UnixEpoch, null);

    [Fact]
    public void Episodes_read_as_season_and_number() =>
        Assert.Equal("S2 E4", new EpisodeRef(2, 4).Code());

    [Fact]
    public void The_line_names_the_next_episode_and_how_much_is_watched()
    {
        var line = Show(new(2, 3), new Episode(2, 4, "Woe's Hollow", new DateOnly(2025, 2, 7), 52), 40, 12).Line(Today);

        Assert.Equal(ShowStatusKind.Next, line.Kind);
        Assert.Equal("Next: S2 E4 · Woe's Hollow · 12 of 40 watched", line.Text());
    }

    [Fact]
    public void A_show_with_nothing_left_is_caught_up_while_running_and_finished_once_ended()
    {
        Assert.Equal("Caught up", Show(new(2, 10), null, 19, 19).Line(Today).Lead);
        Assert.Equal("Finished", Show(new(2, 10), null, 19, 19, status: "Ended").Line(Today).Lead);
    }

    [Fact]
    public void A_next_episode_that_hasnt_aired_is_caught_up_and_gets_no_watched_button()
    {
        var show = Show(new(2, 10), new Episode(3, 1, null, new DateOnly(2027, 1, 15), null), 20, 19);

        Assert.Equal(ShowStatusKind.Upcoming, show.Line(Today).Kind);
        Assert.Equal("Caught up · S3 E1 airs Jan 15, 2027", show.Line(Today).Lead);
        Assert.Null(show.NextToWatch(Today));
    }

    [Fact]
    public void An_episode_with_no_date_hasnt_aired() =>
        Assert.False(new Episode(1, 1, null, null, null).HasAired(Today));

    [Fact]
    public void A_skipped_show_offers_no_next_episode() =>
        Assert.Null(Show(null, new Episode(1, 1, null, new DateOnly(2020, 1, 1), null), 5, 0, state: ScreenState.Skipped).NextToWatch(Today));

    [Fact]
    public void A_show_with_no_list_says_so()
    {
        Assert.Equal("No episode list", Show(null, null, 0, 0, status: null, tvmaze: null).Line(Today).Lead);
        Assert.Null(Show(null, null, 0, 0).WatchedLine());
    }

    [Fact]
    public void Watched_means_at_or_before_the_last_one_in_season_order()
    {
        var through = new EpisodeRef(2, 3);
        Assert.True(new Episode(1, 9, null, null, null).IsWatched(through));
        Assert.True(new Episode(2, 3, null, null, null).IsWatched(through));
        Assert.False(new Episode(2, 4, null, null, null).IsWatched(through));
        Assert.False(new Episode(1, 1, null, null, null).IsWatched(null));
    }

    [Fact]
    public void The_episode_before_steps_back_across_seasons_and_the_first_has_none()
    {
        Episode[] list = [new(1, 1, null, null, null), new(1, 2, null, null, null), new(2, 1, null, null, null)];

        Assert.Equal(new EpisodeRef(1, 2), ShowProgress.Before(list, new EpisodeRef(2, 1)));
        Assert.Null(ShowProgress.Before(list, new EpisodeRef(1, 1)));
    }

    [Fact]
    public void Seasons_group_the_list_in_order()
    {
        Episode[] list = [new(2, 1, null, null, null), new(1, 2, null, null, null), new(1, 1, null, null, null)];

        var seasons = ShowProgress.Seasons(list);

        Assert.Equal([1, 2], seasons.Select(s => s.Number));
        Assert.Equal([1, 2], seasons[0].Episodes.Select(e => e.Number));
        Assert.Equal(2, seasons[0].WatchedCount(new EpisodeRef(1, 2)));
    }

    [Fact]
    public void The_wishlist_is_what_you_dont_own_and_havent_started()
    {
        var movie = new Movie("m", "M", null, null, null, null, null, null, false, ScreenState.Backlog, null, null, DateTimeOffset.UnixEpoch);
        Assert.True(movie.OnWishlist());
        Assert.False((movie with { Owned = true }).OnWishlist());
        Assert.False((movie with { State = ScreenState.Done }).OnWishlist());
        Assert.True(Show(null, null, 0, 0, state: ScreenState.UpNext).OnWishlist());
    }

    [Fact]
    public void A_movie_has_watched_until_its_done_and_the_menu_steps_differ_by_kind()
    {
        Assert.Equal((ScreenState.InProgress, "Start watching"), ScreenState.UpNext.MovieForward());
        Assert.Null(ScreenState.InProgress.MovieForward());
        Assert.Equal((ScreenState.Done, "Mark done"), ScreenState.InProgress.ShowForward());
        Assert.Equal(["Backlog", "Up next", "In progress", "Done", "Skipped"], ScreenStates.All.Select(s => s.Label()));
    }

    [Fact]
    public void Facts_read_naturally()
    {
        var movie = new Movie("m", "Heat", 1995, "Michael Mann", 170, null, null, null, false, ScreenState.Backlog, null, null, DateTimeOffset.UnixEpoch);
        Assert.Equal("1995 · 2 hr 50 min", ScreenFormat.Facts(movie));
        Assert.Equal("2016 · BBC Three · Ended", ScreenFormat.Facts(Show(null, null, 0, 0, status: "Ended") with { Year = 2016, Network = "BBC Three" }));
        Assert.Equal("Future unclear", ScreenFormat.Status("To Be Determined"));
    }
}
