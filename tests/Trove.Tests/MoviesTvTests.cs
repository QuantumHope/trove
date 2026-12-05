using Microsoft.Extensions.DependencyInjection;
using Trove.Core.MoviesTv;
using Trove.UI.MoviesTv;
using Trove.UI.Pages;

namespace Trove.Tests;

public sealed class MoviesTvBoardTests : BunitContext
{
    private readonly FakeMoviesTvBoard board = new();

    public MoviesTvBoardTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<IMoviesTvBoard>(board);
    }

    private static DateOnly Today => DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);

    [Fact]
    public void Movies_and_shows_share_the_columns_each_with_its_kind_and_a_show_with_its_next_episode()
    {
        var page = Render<MoviesAndTv>();

        Assert.Contains("Arrival", page.Find("[aria-label='Up next']").TextContent, StringComparison.Ordinal);
        Assert.Equal("Movie", page.Find("[data-movie=arrival] .trove-kind-tag").TextContent);
        Assert.Equal("TV", page.Find("[data-show=severance] .trove-kind-tag").TextContent);

        var severance = page.Find("[data-show=severance]");
        Assert.Contains("Next: S2 E1", severance.QuerySelector(".trove-show-line")!.TextContent, StringComparison.Ordinal);
        Assert.Contains("Episode 2.1", severance.QuerySelector(".trove-show-line")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("9 of 19 watched", severance.QuerySelector(".trove-show-count")!.TextContent);
        Assert.Equal("✓ Watched S2 E1", severance.QuerySelector(".trove-show-watched")!.TextContent);
        Assert.Contains("In progress", page.Find("[role=tab][aria-selected=true]").TextContent, StringComparison.Ordinal);

        // A movie watched says when; one in the Backlog you don't own is on the wishlist.
        Assert.Contains("Watched Nov 20, 2026", page.Find("[data-movie=matrix]").TextContent, StringComparison.Ordinal);
        Assert.Contains("is-wishlist", page.Find("[data-movie=dune2]").ClassList);
        Assert.Empty(page.FindAll("[data-movie=matrix] .trove-movie-watched"));
    }

    [Fact]
    public void Each_row_has_one_next_step_skip_while_waiting_and_the_rest_in_the_menu()
    {
        var page = Render<MoviesAndTv>();

        // Backlog: the step is Up next, Skip sits beside the menu, and Watched is in the menu.
        var dune = page.Find("[data-movie=dune2]");
        Assert.Equal("Up next", dune.QuerySelector(".trove-row-forward")!.TextContent);
        Assert.NotNull(dune.QuerySelector(".trove-screen-skip-button"));
        page.Find("[data-movie=dune2] .trove-menu-button").Click();
        Assert.NotNull(page.Find("[data-movie=dune2]").QuerySelector(".trove-movie-watched-menu"));
        Assert.Null(page.Find("[data-movie=dune2]").QuerySelector(".trove-menu-item.trove-screen-skip"));

        // Up next: the step is Watched.
        var arrival = page.Find("[data-movie=arrival]");
        Assert.Equal("✓ Watched", arrival.QuerySelector(".trove-row-forward")!.TextContent);
        Assert.NotNull(arrival.QuerySelector(".trove-screen-skip-button"));

        // Done: no button, and Skip is in the menu.
        var matrix = page.Find("[data-movie=matrix]");
        Assert.Null(matrix.QuerySelector(".trove-row-forward"));
        Assert.Null(matrix.QuerySelector(".trove-screen-skip-button"));
        page.Find("[data-movie=matrix] .trove-menu-button").Click();
        Assert.NotNull(page.Find("[data-movie=matrix]").QuerySelector(".trove-menu-item.trove-screen-skip"));

        // A show typed in with no episodes, in the Backlog: the step is Up next.
        Assert.Equal("Up next", page.Find("[data-show=local] .trove-row-forward").TextContent);

        // A show in progress with an episode out: the step marks it watched, and Skip is in the menu.
        var severance = page.Find("[data-show=severance]");
        Assert.StartsWith("✓ Watched", severance.QuerySelector(".trove-row-forward")!.TextContent, StringComparison.Ordinal);
        Assert.Null(severance.QuerySelector(".trove-screen-skip-button"));

        page.Find("[data-movie=dune2] .trove-screen-skip-button").Click();
        Assert.Equal(ScreenState.Skipped, board.MovieById("dune2").State);
    }

    [Fact]
    public void The_kind_filter_shows_movies_or_tv_and_counts_each()
    {
        var page = Render<MoviesAndTv>();
        Assert.Equal("6", page.Find("[data-kind=All] .trove-count").TextContent.Trim());
        Assert.Equal("3", page.Find("[data-kind=Movies] .trove-count").TextContent.Trim());
        Assert.Equal("3", page.Find("[data-kind=TV] .trove-count").TextContent.Trim());

        page.Find("[data-kind=TV]").Click();
        Assert.Empty(page.FindAll("[data-movie]"));
        Assert.Equal(3, page.FindAll("[data-show]").Count);
        Assert.Equal("true", page.Find("[data-kind=TV]").GetAttribute("aria-pressed"));
        Assert.Equal("Move something here when you want to watch it soon.", page.Find("[aria-label='Up next'] .trove-empty").TextContent);

        page.Find("[data-kind=Movies]").Click();
        Assert.Empty(page.FindAll("[data-show]"));
        Assert.Equal("Start a movie and it waits here until you've seen it.", page.Find("[aria-label='In progress'] .trove-empty").TextContent);
    }

    [Fact]
    public void The_wishlist_filter_keeps_only_what_you_dont_own_and_havent_started()
    {
        var page = Render<MoviesAndTv>();

        page.Find("[data-filter=Wishlist]").Click();

        Assert.Single(page.FindAll("[data-movie]"));
        Assert.NotNull(page.Find("[data-movie=dune2]"));
        Assert.Empty(page.FindAll("[data-show]"));
        Assert.Equal("Nothing on your wishlist here.", page.Find("[aria-label='Up next'] .trove-empty").TextContent);
    }

    [Fact]
    public void Watched_on_a_show_marks_the_next_episode_and_can_be_undone()
    {
        var page = Render<MoviesAndTv>();

        page.Find("[data-show=severance] .trove-show-watched").Click();

        var (id, request) = board.Progress.Single();
        Assert.Equal("severance", id);
        Assert.Equal(new ProgressRequest(2, 1, Today), request);
        Assert.Contains("Next: S2 E2", page.Find("[data-show=severance] .trove-show-line").TextContent, StringComparison.Ordinal);
        Assert.Contains("Watched S2 E1 of Severance", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);

        page.Find(".trove-undo-action").Click();

        Assert.Equal(new ProgressRequest(1, 9, Today), board.Progress[^1].Request);
        Assert.Contains("Next: S2 E1", page.Find("[data-show=severance] .trove-show-line").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Watching_the_last_episode_of_a_show_that_ended_finishes_it_and_asks_for_a_rating()
    {
        var page = Render<MoviesAndTv>();

        page.Find("[data-show=fleabag] .trove-show-watched").Click();

        Assert.Contains("Fleabag", page.Find("[aria-label=Done]").TextContent, StringComparison.Ordinal);
        Assert.Equal("Finished! Rate it", page.Find(".trove-dialog h2").TextContent);
        page.Find(".trove-dialog .trove-stars").KeyDown("End");
        page.Find(".trove-rate-save").Click();

        Assert.Equal(("fleabag", (decimal?)5m), board.Ratings.Single());
        Assert.Contains("Finished Fleabag and rated it 5 of 5", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
        Assert.Contains("Finished", page.Find("[data-show=fleabag] .trove-show-line").TextContent, StringComparison.Ordinal);

        // Undo puts the episode, the column and the rating back.
        page.Find(".trove-undo-action").Click();

        page.WaitForAssertion(() =>
        {
            var fleabag = board.ShowById("fleabag");
            Assert.Equal(new EpisodeRef(2, 5), fleabag.WatchedThrough);
            Assert.Equal(ScreenState.InProgress, fleabag.State);
            Assert.Null(fleabag.Rating);
            Assert.Contains("Fleabag", page.Find("[aria-label='In progress']").TextContent, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Watched_on_a_movie_asks_for_a_rating_then_moves_it_to_done_with_today()
    {
        var page = Render<MoviesAndTv>();

        page.Find("[data-movie=arrival] .trove-movie-watched").Click();
        Assert.Empty(board.MovieMoves);
        page.Find(".trove-dialog .trove-stars").KeyDown("End");
        page.Find(".trove-rate-save").Click();

        var (id, move) = board.MovieMoves.Single();
        Assert.Equal("arrival", id);
        Assert.Equal(new MoveMovieRequest(ScreenState.Done, Today), move);
        Assert.Contains("Arrival", page.Find("[aria-label=Done]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Watched Arrival and rated it 5 of 5", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);

        page.Find(".trove-undo-action").Click();

        Assert.Equal(ScreenState.UpNext, board.MovieById("arrival").State);
        Assert.Null(board.MovieById("arrival").WatchedOn);
        Assert.Null(board.MovieById("arrival").Rating);
    }

    [Fact]
    public void Cancelling_the_rating_leaves_the_movie_where_it_was()
    {
        var page = Render<MoviesAndTv>();

        page.Find("[data-movie=arrival] .trove-movie-watched").Click();
        page.Find(".trove-dialog-actions .is-quiet").Click();

        Assert.Empty(board.MovieMoves);
        Assert.Contains("Arrival", page.Find("[aria-label='Up next']").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void A_movie_picked_from_wikidata_goes_to_the_backlog_with_its_ids()
    {
        var page = Render<MoviesAndTv>();
        page.Find(".trove-add-open").Click();
        Assert.Contains("Wikidata", page.Find(".trove-add-screen .trove-credit").TextContent, StringComparison.Ordinal);

        page.Find("#screen-search").Input("Heat");
        page.Find("form[role=search]").Submit();
        var match = page.Find("[data-match=Q1140317]");
        Assert.Contains("1995 · Directed by Michael Mann · 2 hr 50 min", match.TextContent, StringComparison.Ordinal);
        page.Find("#add-screen input[value=owned]").Change(true);
        match.QuerySelector(".trove-match-add")!.Click();

        var added = board.MovieAdds.Single();
        Assert.Equal(new AddMovieRequest("Heat", 1995, "Michael Mann", 170, null, true, "Q1140317", "tt0113277"), added);
        Assert.Contains("Heat", page.Find("[aria-label=Backlog]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Added Heat to the Backlog as owned", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("#add-screen"));
    }

    [Fact]
    public void A_show_picked_from_tvmaze_carries_its_tvmaze_id_and_the_panel_credits_tvmaze()
    {
        var page = Render<MoviesAndTv>();
        page.Find(".trove-add-open").Click();
        page.Find("#add-screen input[value=show]").Change(true);

        Assert.Contains("TVmaze", page.Find(".trove-add-screen .trove-credit").TextContent, StringComparison.Ordinal);
        Assert.Equal("Search TVmaze, such as Severance", page.Find("#screen-search").GetAttribute("placeholder"));
        page.Find("#screen-search").Input("Slow Horses");
        page.Find("form[role=search]").Submit();

        Assert.Equal("Slow Horses", board.ShowLookups.Single());
        Assert.Empty(board.MovieLookups);
        var match = page.Find("[data-match='51617']");
        Assert.Contains("2022 · Apple TV+ · Running", match.TextContent, StringComparison.Ordinal);
        Assert.Contains("dumping ground", match.QuerySelector(".trove-match-description")!.TextContent, StringComparison.Ordinal);
        match.QuerySelector(".trove-match-add")!.Click();

        Assert.Equal(new AddShowRequest("Slow Horses", 2022, "Apple TV+", null, false, 51617), board.ShowAdds.Single());
        Assert.Contains("Added Slow Horses to your wishlist", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void When_the_lookup_doesnt_answer_the_typed_form_opens_with_the_reason_and_the_title_kept()
    {
        board.LookupError = "Wikidata didn't answer. Type the movie in instead.";
        var page = Render<MoviesAndTv>();
        page.Find(".trove-add-open").Click();

        page.Find("#screen-search").Input("Paterson");
        page.Find("form[role=search]").Submit();

        Assert.Contains("Wikidata didn't answer", page.Find(".trove-lookup-error").TextContent, StringComparison.Ordinal);
        Assert.Equal("Paterson", page.Find("#add-movie-title").GetAttribute("value"));
        page.Find("#add-movie-year").Change("2016");
        page.Find("#add-movie-minutes").Change("118");
        page.Find(".trove-screen-form").Submit();

        Assert.Equal(new AddMovieRequest("Paterson", 2016, null, 118), board.MovieAdds.Single());
    }

    [Fact]
    public void A_search_tvmaze_has_nothing_for_says_so_and_types_it_in_as_a_show()
    {
        var page = Render<MoviesAndTv>();
        page.Find(".trove-add-open").Click();
        page.Find("#add-screen input[value=show]").Change(true);

        page.Find("#screen-search").Input("Nowhere Show");
        page.Find("form[role=search]").Submit();
        Assert.Contains("TVmaze has no show called", page.Find(".trove-add-screen").TextContent, StringComparison.Ordinal);

        page.Find(".trove-type-in").Click();
        Assert.Equal("Nowhere Show", page.Find("#add-show-title").GetAttribute("value"));
        page.Find("#add-show-network").Input("Public access");
        page.Find(".trove-screen-form").Submit();

        Assert.Equal(new AddShowRequest("Nowhere Show", null, "Public access"), board.ShowAdds.Single());
    }

    [Fact]
    public void Removing_a_show_can_be_undone_with_its_place_in_it()
    {
        var page = Render<MoviesAndTv>();
        page.Find("[data-show=severance] .trove-menu-button").Click();

        page.Find("[data-show=severance] .trove-screen-remove").Click();
        Assert.Empty(page.FindAll("[data-show=severance]"));
        Assert.Contains("and your place in it (S1 E9)", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);

        page.Find(".trove-undo-action").Click();

        Assert.Equal(44933, board.ShowAdds.Single().TvmazeId);
        var back = page.Find("[aria-label='In progress'] [data-show=s1]");
        Assert.Contains("Severance", back.TextContent, StringComparison.Ordinal);
        Assert.Contains("Next: S2 E1", back.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Undoing_a_remove_puts_back_details_edited_over_tvmazes()
    {
        await board.UpdateShowAsync("severance", new UpdateShowRequest("Severance (Lumon)", 2022, "Apple", null, false));
        board.ShowUpdates.Clear();
        var page = Render<MoviesAndTv>();
        page.Find("[data-show=severance] .trove-menu-button").Click();
        page.Find("[data-show=severance] .trove-screen-remove").Click();

        page.Find(".trove-undo-action").Click();

        var (id, update) = board.ShowUpdates.Single();
        Assert.Equal(("Severance (Lumon)", "Apple"), (update.Title, update.Network));
        Assert.Contains("Severance (Lumon)", page.Find($"[data-show={id}]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void A_search_answer_after_type_it_in_is_dropped_and_the_typed_form_kept()
    {
        board.Clear();
        var answer = new TaskCompletionSource<MovieLookup>();
        board.PendingMovieLookup = answer;
        var page = Render<MoviesAndTv>();
        page.Find("#screen-search").Input("Heat");
        page.Find("form[role=search]").Submit();

        page.Find(".trove-type-in").Click();
        page.Find("#add-movie-year").Change("1995");
        answer.SetResult(new MovieLookup([], "Wikidata didn't answer. Type the movie in instead."));

        page.WaitForAssertion(() => Assert.Equal("1995", page.Find("#add-movie-year").GetAttribute("value")));
        Assert.Empty(page.FindAll(".trove-lookup-error"));
    }

    [Fact]
    public void Opening_another_movie_on_the_same_page_closes_the_last_ones_form()
    {
        var page = Render<MoviePage>(p => p.Add(x => x.Id, "matrix"));
        page.Find(".trove-screen-edit").Click();
        Assert.NotEmpty(page.FindAll(".trove-screen-form"));

        page.Render(p => p.Add(x => x.Id, "arrival"));

        Assert.Empty(page.FindAll(".trove-screen-form"));
        Assert.Contains("Arrival", page.Find("h1").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Removing_a_movie_can_be_undone_with_its_day_and_rating()
    {
        var page = Render<MoviesAndTv>();
        page.Find("[data-movie=matrix] .trove-menu-button").Click();
        page.Find("[data-movie=matrix] .trove-screen-remove").Click();

        page.Find(".trove-undo-action").Click();

        var back = page.Find("[aria-label=Done] .trove-movie");
        Assert.Contains("Watched Nov 20, 2026", back.TextContent, StringComparison.Ordinal);
        Assert.Equal(new MoveMovieRequest(ScreenState.Done, Today, new DateOnly(2026, 11, 20)), board.MovieMoves.Single().Request);
        Assert.Equal(4.5m, board.Ratings.Single().Rating);
    }

    [Fact]
    public void Marking_a_wishlist_movie_owned_takes_it_off_the_wishlist_and_undo_puts_it_back()
    {
        var page = Render<MoviesAndTv>();
        page.Find("[data-movie=dune2] .trove-menu-button").Click();

        page.Find("[data-movie=dune2] .trove-screen-own").Click();

        Assert.True(board.MovieUpdates.Single().Request.Owned);
        Assert.Contains("It's off your wishlist", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("is-wishlist", page.Find("[data-movie=dune2]").ClassList);

        page.Find(".trove-undo-action").Click();
        Assert.Contains("is-wishlist", page.Find("[data-movie=dune2]").ClassList);
    }

    [Fact]
    public void Checking_for_new_episodes_from_the_menu_says_how_many_came()
    {
        board.Upcoming.Add(("severance", new Episode(2, 11, "Bonus", new DateOnly(2025, 3, 28), 50)));
        var page = Render<MoviesAndTv>();
        page.Find("[data-show=severance] .trove-menu-button").Click();

        page.Find("[data-show=severance] .trove-show-refresh").Click();

        Assert.Equal("severance", board.Refreshes.Single());
        Assert.Contains("1 new episode of Severance", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
        Assert.Equal("9 of 20 watched", page.Find("[data-show=severance] .trove-show-count").TextContent);
    }

    [Fact]
    public void A_typed_show_has_no_watched_button_and_no_refresh()
    {
        var page = Render<MoviesAndTv>();

        var local = page.Find("[data-show=local]");
        Assert.Empty(local.QuerySelectorAll(".trove-show-watched"));
        page.Find("[data-show=local] .trove-menu-button").Click();
        Assert.Empty(page.FindAll("[data-show=local] .trove-show-refresh"));
    }

    [Fact]
    public void An_empty_board_opens_with_the_add_form()
    {
        board.Clear();
        var page = Render<MoviesAndTv>();

        Assert.NotEmpty(page.FindAll("#add-screen"));
    }

    [Fact]
    public void A_board_that_doesnt_load_says_why_and_offers_another_try()
    {
        board.LoadFailure = "The Trove module is turned off in CORA (Admin → Modules).";
        var page = Render<MoviesAndTv>();

        Assert.Contains("turned off in CORA", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);
        board.LoadFailure = null;
        page.Find("[role=alert] .trove-button").Click();
        Assert.NotEmpty(page.FindAll("[data-show]"));
    }
}

public sealed class ShowPageTests : BunitContext
{
    private readonly FakeMoviesTvBoard board = new();

    public ShowPageTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<IMoviesTvBoard>(board);
    }

    private static DateOnly Today => DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);

    [Fact]
    public void Episodes_are_grouped_by_season_with_the_watched_ones_ticked_and_the_next_marked()
    {
        var page = Render<ShowPage>(p => p.Add(x => x.Id, "severance"));

        Assert.Equal(2, page.FindAll(".trove-season").Count);
        Assert.Contains("All 9 watched", page.Find("[data-season='1'] .trove-season-count").TextContent, StringComparison.Ordinal);
        Assert.Equal("0 of 10 watched", page.Find("[data-season='2'] .trove-season-count").TextContent);
        Assert.Equal(9, page.FindAll(".trove-episode.is-watched").Count);
        Assert.Contains("is-next", page.Find("[data-episode='S2 E1']").ClassList);
        // The season you're in is open; the one finished is folded.
        Assert.True(page.Find("[data-season='2']").HasAttribute("open"));
        Assert.False(page.Find("[data-season='1']").HasAttribute("open"));
        Assert.Equal("https://www.tvmaze.com/shows/44933/severance", page.Find(".trove-tvmaze-link").GetAttribute("href"));
        Assert.Contains("Details from TVmaze", page.Find(".trove-tvmaze-link").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Watched_up_to_here_sets_the_progress_and_unmark_steps_back_one()
    {
        var page = Render<ShowPage>(p => p.Add(x => x.Id, "severance"));

        page.Find("[data-episode='S2 E3'] .trove-episode-upto").Click();

        Assert.Equal(new ProgressRequest(2, 3, Today), board.Progress.Single().Request);
        Assert.Equal(12, page.FindAll(".trove-episode.is-watched").Count);
        Assert.Contains("Next: S2 E4", page.Find(".trove-show-summary").TextContent, StringComparison.Ordinal);
        Assert.Contains("Marked watched up to S2 E3", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);

        page.Find("[data-episode='S2 E3'] .trove-episode-unmark").Click();

        Assert.Equal(new ProgressRequest(2, 2, Today), board.Progress[^1].Request);
        Assert.Equal(11, page.FindAll(".trove-episode.is-watched").Count);
    }

    [Fact]
    public async Task Unmarking_the_first_episode_clears_the_progress()
    {
        await board.SetProgressAsync("severance", new ProgressRequest(1, 1));
        board.Progress.Clear();
        var page = Render<ShowPage>(p => p.Add(x => x.Id, "severance"));

        page.Find("[data-episode='S1 E1'] .trove-episode-unmark").Click();

        Assert.Equal(new ProgressRequest(null, null, Today), board.Progress.Single().Request);
        Assert.Empty(page.FindAll(".trove-episode.is-watched"));
        Assert.Contains("Cleared your progress", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Checking_for_new_episodes_adds_them_and_says_so()
    {
        board.Upcoming.Add(("severance", new Episode(3, 1, "Return", new DateOnly(2026, 1, 9), 55)));
        var page = Render<ShowPage>(p => p.Add(x => x.Id, "severance"));

        page.Find(".trove-show-refresh").Click();

        Assert.Equal(3, page.FindAll(".trove-season").Count);
        Assert.Contains("1 new episode", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void A_typed_show_says_why_there_are_no_episodes_and_offers_no_refresh()
    {
        var page = Render<ShowPage>(p => p.Add(x => x.Id, "local"));

        Assert.Contains("typed in", page.Find(".trove-episodes .trove-empty").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll(".trove-show-refresh"));
        Assert.Empty(page.FindAll(".trove-tvmaze-link"));
    }

    [Fact]
    public void Finishing_from_the_page_asks_for_a_rating()
    {
        var page = Render<ShowPage>(p => p.Add(x => x.Id, "fleabag"));

        page.Find(".trove-show-watched").Click();

        Assert.Equal(ScreenState.Done, board.ShowById("fleabag").State);
        Assert.Equal("Finished! Rate it", page.Find(".trove-dialog h2").TextContent);
        Assert.Contains("Finished", page.Find(".trove-show-summary").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Removing_a_show_from_its_page_offers_to_put_it_back()
    {
        var page = Render<ShowPage>(p => p.Add(x => x.Id, "severance"));

        page.Find(".trove-screen-remove").Click();
        Assert.Contains("Severance is off the board", page.Find(".trove-screen-removed").TextContent, StringComparison.Ordinal);
        Assert.Contains("S1 E9", page.Find(".trove-screen-removed").TextContent, StringComparison.Ordinal);

        page.Find(".trove-put-back").Click();

        var back = board.ShowAdds.Single();
        Assert.Equal(44933, back.TvmazeId);
        Assert.EndsWith("library/shows/s1", Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().Uri, StringComparison.Ordinal);
    }
}

public sealed class MoviePageTests : BunitContext
{
    private readonly FakeMoviesTvBoard board = new();

    public MoviePageTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<IMoviesTvBoard>(board);
    }

    [Fact]
    public void A_movies_page_shows_who_directed_it_and_its_links()
    {
        var page = Render<MoviePage>(p => p.Add(x => x.Id, "matrix"));

        Assert.Equal("The Matrix", page.Find("h1").TextContent);
        Assert.Equal("Directed by Lana Wachowski, Lilly Wachowski", page.Find(".trove-screen-credit").TextContent);
        Assert.Contains("Watched Nov 20, 2026", page.Find(".trove-movie-detail").TextContent, StringComparison.Ordinal);
        Assert.Contains(page.FindAll(".trove-screen-links a"), a => a.GetAttribute("href") == "https://www.wikidata.org/wiki/Q83495");
        Assert.Contains(page.FindAll(".trove-screen-links a"), a => a.GetAttribute("href") == "https://www.imdb.com/title/tt0133093/");
        Assert.Empty(page.FindAll(".trove-movie-watched"));
    }

    [Fact]
    public void Editing_a_movies_details_saves_them()
    {
        var page = Render<MoviePage>(p => p.Add(x => x.Id, "arrival"));
        page.Find(".trove-screen-edit").Click();

        page.Find("#edit-movie-minutes").Change("118");
        page.Find(".trove-screen-form").Submit();

        Assert.Equal(118, board.MovieUpdates.Single().Request.RuntimeMinutes);
        Assert.Contains("1 hr 58 min", page.Find(".trove-movie-detail").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void The_status_list_moves_the_movie_and_done_asks_for_a_rating_first()
    {
        var page = Render<MoviePage>(p => p.Add(x => x.Id, "arrival"));

        page.Find(".trove-state-select").Change(nameof(ScreenState.InProgress));
        Assert.Equal(ScreenState.InProgress, board.MovieMoves.Single().Request.State);

        page.Find(".trove-state-select").Change(nameof(ScreenState.Done));
        Assert.Single(board.MovieMoves);
        page.Find(".trove-rate-none").Click();

        Assert.Equal(ScreenState.Done, board.MovieMoves[^1].Request.State);
        Assert.Contains("Watched", page.Find(".trove-movie-detail").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Removing_a_movie_from_its_page_can_be_put_back()
    {
        var page = Render<MoviePage>(p => p.Add(x => x.Id, "matrix"));

        page.Find(".trove-screen-remove").Click();
        Assert.Contains("The Matrix is off the board", page.Find(".trove-screen-removed").TextContent, StringComparison.Ordinal);

        page.Find(".trove-put-back").Click();

        var added = board.MovieAdds.Single();
        Assert.Equal("Q83495", added.WikidataId);
        Assert.Equal("tt0133093", added.ImdbId);
        Assert.Equal(4.5m, board.Ratings.Single().Rating);
    }
}
