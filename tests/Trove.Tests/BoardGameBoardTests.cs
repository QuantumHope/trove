using Microsoft.Extensions.DependencyInjection;
using Trove.Core.BoardGames;
using Trove.UI.BoardGames;
using Trove.UI.Pages;

namespace Trove.Tests;

public sealed class BoardGameBoardTests : BunitContext
{
    private readonly FakeShelf shelf = new();

    public BoardGameBoardTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<IBoardGameShelf>(shelf);
    }

    private static DateOnly Today => DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);

    [Fact]
    public void A_game_picked_from_wikidata_goes_to_the_backlog_with_its_item_and_owned()
    {
        var page = Render<BoardGames>();
        page.Find(".trove-add-open").Click();

        page.Find("#game-search").Input("Azul");
        page.Find("form[role=search]").Submit();
        Assert.Equal("Azul", shelf.Lookups.Single());
        page.Find("#add-game input[value=owned]").Change(true);
        page.Find("[data-match=Q42] .trove-match-add").Click();

        var added = shelf.Adds.Single();
        Assert.Equal("Q42", added.WikidataId);
        Assert.Equal("Azul", added.Name);
        Assert.Equal(2, added.MinPlayers);
        Assert.True(added.Owned);
        Assert.Contains("Azul", page.Find("[aria-label='Backlog']").TextContent, StringComparison.Ordinal);
        Assert.Contains("Added Azul to the Backlog as owned", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("#add-game"));
    }

    [Fact]
    public void When_wikidata_doesnt_answer_the_typed_form_opens_with_the_name_kept()
    {
        shelf.LookupError = "Wikidata didn't answer. Type the game in instead.";
        var page = Render<BoardGames>();
        page.Find(".trove-add-open").Click();

        page.Find("#game-search").Input("Heat");
        page.Find("form[role=search]").Submit();

        Assert.Contains("Wikidata didn't answer", page.Find(".trove-add-game").TextContent, StringComparison.Ordinal);
        Assert.Equal("Heat", page.Find("#add-game-name").GetAttribute("value"));
        page.Find("#add-game-min").Change("1");
        page.Find("#add-game-max").Change("6");
        page.Find(".trove-game-form").Submit();

        var added = shelf.Adds.Single();
        Assert.Equal(new AddBoardGameRequest("Heat", null, 1, 6), added);
    }

    [Fact]
    public void A_search_wikidata_has_nothing_for_says_so_and_offers_typing_it_in()
    {
        var page = Render<BoardGames>();
        page.Find(".trove-add-open").Click();

        page.Find("#game-search").Input("Nothing like it");
        page.Find("form[role=search]").Submit();

        Assert.Contains("no board game called", page.Find(".trove-add-game").TextContent, StringComparison.Ordinal);
        page.Find(".trove-type-in").Click();
        Assert.Equal("Nothing like it", page.Find("#add-game-name").GetAttribute("value"));
    }

    [Fact]
    public void A_refused_typed_game_shows_the_modules_reason_and_keeps_what_was_typed()
    {
        shelf.AddFailure = "The fewest players is more than the most.";
        var page = Render<BoardGames>();
        page.Find(".trove-add-open").Click();
        page.Find(".trove-type-in").Click();

        page.Find("#add-game-name").Input("Odd one");
        page.Find(".trove-game-form").Submit();

        Assert.Contains("fewest players", page.Find(".trove-add-game [role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Equal("Odd one", page.Find("#add-game-name").GetAttribute("value"));
    }

    [Fact]
    public void A_game_already_on_the_shelf_says_where_it_is()
    {
        var page = Render<BoardGames>();
        page.Find(".trove-add-open").Click();
        page.Find(".trove-type-in").Click();

        page.Find("#add-game-name").Input("catan");
        page.Find(".trove-game-form").Submit();

        Assert.Contains("already on the shelf", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
        Assert.Single(page.FindAll("[data-game=catan]"));
    }

    [Fact]
    public void Logging_a_play_sends_todays_date_moves_the_game_to_in_progress_and_can_be_undone()
    {
        var page = Render<BoardGames>();

        page.Find("[data-game=catan] .trove-game-log").Click();
        Assert.Equal(Today.ToString("yyyy-MM-dd"), page.Find("#play-day").GetAttribute("value"));
        page.Find("#play-players").Input("  Sam, Alex  ");
        page.Find(".trove-play-dialog").Submit();

        var (id, request) = shelf.Plays.Single();
        Assert.Equal("catan", id);
        Assert.Equal(new LogPlayRequest(Today, "Sam, Alex", null, Today), request);
        Assert.Contains("Catan", page.Find("[aria-label='In progress']").TextContent, StringComparison.Ordinal);
        Assert.Contains("1 play", page.Find("[data-game=catan]").TextContent, StringComparison.Ordinal);
        Assert.Contains("It's in In progress now", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);

        page.Find(".trove-undo-action").Click();

        Assert.Single(shelf.RemovedPlays);
        Assert.Contains("Catan", page.Find("[aria-label='Up next']").TextContent, StringComparison.Ordinal);
        Assert.Contains("Not played yet", page.Find("[data-game=catan]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void A_play_for_a_day_that_hasnt_happened_cant_be_logged()
    {
        var page = Render<BoardGames>();
        page.Find("[data-game=catan] .trove-game-log").Click();

        page.Find("#play-day").Change(Today.AddDays(2).ToString("yyyy-MM-dd"));

        Assert.Contains("hasn't happened yet", page.Find(".trove-play-dialog [role=alert]").TextContent, StringComparison.Ordinal);
        Assert.True(page.Find(".trove-play-dialog [type=submit]").HasAttribute("disabled"));
    }

    [Fact]
    public void Moving_to_done_asks_for_a_rating_and_saves_both()
    {
        var page = Render<BoardGames>();
        page.Find("[data-game=catan] .trove-menu-button").Click();

        page.Find($"[data-game=catan] [data-move={GameState.Done}]").Click();
        Assert.Empty(shelf.Moves);
        page.Find(".trove-dialog .trove-stars").KeyDown("End");
        page.Find(".trove-rate-save").Click();

        Assert.Equal(("catan", GameState.Done), shelf.Moves.Single());
        Assert.Equal(5m, shelf.Ratings.Single().Rating);
        Assert.Contains("Catan", page.Find("[aria-label=Done]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void A_move_that_saved_shows_even_when_the_rating_after_it_doesnt()
    {
        shelf.RateFailure = "CORA didn't answer.";
        var page = Render<BoardGames>();
        page.Find("[data-game=catan] .trove-menu-button").Click();

        page.Find($"[data-game=catan] [data-move={GameState.Done}]").Click();
        page.Find(".trove-dialog .trove-stars").KeyDown("End");
        page.Find(".trove-rate-save").Click();

        Assert.Contains("Moved Catan to Done, but the rating didn't save.", page.Find(".trove-banner.is-error").TextContent, StringComparison.Ordinal);
        Assert.Contains("Catan", page.Find("[aria-label=Done]").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("Catan", page.Find("[aria-label='Up next']").TextContent, StringComparison.Ordinal);

        // The move keeps its Undo.
        page.Find(".trove-undo-action").Click();
        Assert.Contains("Catan", page.Find("[aria-label='Up next']").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Putting_a_removed_game_back_says_when_not_all_of_it_came_back()
    {
        var page = Render<BoardGames>();
        page.Find("[data-game=wingspan] .trove-menu-button").Click();
        page.Find("[data-game=wingspan] .trove-game-remove").Click();
        shelf.RateFailure = "CORA didn't answer.";

        page.Find(".trove-undo-action").Click();

        Assert.Contains("Wingspan is back on the shelf, but not all of it", page.Find(".trove-banner.is-error").TextContent, StringComparison.Ordinal);
        Assert.Contains("Wingspan", page.Find("[aria-label=Done]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void With_nothing_up_next_the_shelf_opens_on_a_column_with_games()
    {
        shelf.Set("catan", GameState.Backlog);
        var page = Render<BoardGames>();

        Assert.Contains("is-current", page.Find("[aria-label=Backlog]").ClassList);
    }

    [Fact]
    public void Narrowing_the_shelf_moves_off_a_column_it_emptied()
    {
        var page = Render<BoardGames>();
        Assert.Contains("is-current", page.Find("[aria-label='Up next']").ClassList);

        page.Find("[data-filter=Wishlist]").Click();

        Assert.Contains("is-current", page.Find("[aria-label=Backlog]").ClassList);
    }

    [Fact]
    public void The_games_page_shown_for_a_game_thats_gone_shows_nothing_of_the_last_game()
    {
        var page = Render<BoardGameDetail>(p => p.Add(x => x.Id, "wingspan"));
        Assert.Contains("Wingspan", page.Markup, StringComparison.Ordinal);

        page.Render(p => p.Add(x => x.Id, "gone"));

        Assert.DoesNotContain("Wingspan", page.Markup, StringComparison.Ordinal);
        Assert.Contains("isn't on the shelf any more", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Searching_for_another_game_types_in_that_name_not_the_one_from_before()
    {
        shelf.LookupError = "Wikidata didn't answer. Type the game in instead.";
        var page = Render<BoardGames>();
        page.Find(".trove-add-open").Click();
        page.Find("#game-search").Input("Heat");
        page.Find("form[role=search]").Submit();
        Assert.Equal("Heat", page.Find("#add-game-name").GetAttribute("value"));

        page.Find(".trove-back-to-search").Click();
        page.Find("#game-search").Input("Brass");
        page.Find("form[role=search]").Submit();

        Assert.Equal("Brass", page.Find("#add-game-name").GetAttribute("value"));
    }

    [Fact]
    public void Hidden_skipped_games_arent_counted_in_the_filter()
    {
        var page = Render<BoardGames>();
        page.Find("[data-game=catan] .trove-menu-button").Click();
        page.Find("[data-game=catan] .trove-game-skip").Click();

        Assert.Equal("2", page.Find("[data-filter=All] .trove-count").TextContent.Trim());
        Assert.Equal("0", page.Find("[data-filter=Owned] .trove-count").TextContent.Trim());

        page.Find(".trove-show-ignored").Click();
        Assert.Equal("3", page.Find("[data-filter=All] .trove-count").TextContent.Trim());

        page.Find("[data-filter=Wishlist]").Click();
        Assert.Contains("Skipped games aren't on your wishlist.", page.Find("[aria-label=Skipped]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void A_game_added_without_saying_you_own_it_goes_on_the_wishlist()
    {
        var page = Render<BoardGames>();
        page.Find(".trove-add-open").Click();
        Assert.Equal("true", page.Find("#add-game input[value=wishlist]").HasAttribute("checked") ? "true" : "false");

        page.Find("#game-search").Input("Azul");
        page.Find("form[role=search]").Submit();
        page.Find("[data-match=Q42] .trove-match-add").Click();

        Assert.False(shelf.Adds.Single().Owned);
        Assert.Contains("Added Azul to your wishlist", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
        Assert.Contains("is-wishlist", page.Find("[data-game=new1]").ClassList);
    }

    [Fact]
    public void Wishlist_games_in_the_backlog_are_marked_apart_from_owned_ones()
    {
        var page = Render<BoardGames>();

        var wished = page.Find("[data-game=cascadia]");
        Assert.Contains("is-wishlist", wished.ClassList);
        Assert.Equal("Wishlist", wished.QuerySelector(".trove-game-wishlist")!.TextContent);
        Assert.Contains("Cascadia", page.Find("[aria-label='Backlog']").TextContent, StringComparison.Ordinal);

        // Owned is marked as before; a game played at a friend's isn't on the wishlist just for not being owned.
        Assert.NotNull(page.Find("[data-game=catan] .trove-game-owned"));
        Assert.DoesNotContain("is-wishlist", page.Find("[data-game=wingspan]").ClassList);
        Assert.Empty(page.FindAll("[data-game=wingspan] .trove-game-wishlist"));
    }

    [Fact]
    public void The_filter_shows_every_game_the_owned_ones_or_the_wishlist()
    {
        var page = Render<BoardGames>();
        Assert.Contains("1", page.Find("[data-filter=Wishlist] .trove-count").TextContent, StringComparison.Ordinal);

        page.Find("[data-filter=Wishlist]").Click();
        Assert.NotEmpty(page.FindAll("[data-game=cascadia]"));
        Assert.Empty(page.FindAll("[data-game=catan]"));
        Assert.Empty(page.FindAll("[data-game=wingspan]"));
        Assert.Equal("true", page.Find("[data-filter=Wishlist]").GetAttribute("aria-pressed"));

        page.Find("[data-filter=Owned]").Click();
        Assert.NotEmpty(page.FindAll("[data-game=catan]"));
        Assert.Empty(page.FindAll("[data-game=cascadia]"));

        page.Find("[data-filter=All]").Click();
        Assert.Equal(3, page.FindAll("[data-game]").Count);
    }

    [Fact]
    public void Marking_a_wishlist_game_owned_takes_it_off_the_wishlist()
    {
        var page = Render<BoardGames>();
        page.Find("[data-game=cascadia] .trove-menu-button").Click();

        page.Find("[data-game=cascadia] .trove-game-own").Click();

        Assert.True(shelf.Updates.Single().Request.Owned);
        Assert.Contains("It's off your wishlist", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("is-wishlist", page.Find("[data-game=cascadia]").ClassList);
        Assert.Contains("Cascadia", page.Find("[aria-label='Backlog']").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Removing_a_game_can_be_undone_with_its_plays()
    {
        var page = Render<BoardGames>();
        page.Find("[data-game=wingspan] .trove-menu-button").Click();

        page.Find("[data-game=wingspan] .trove-game-remove").Click();
        Assert.Empty(page.FindAll("[data-game=wingspan]"));
        Assert.Contains("and its 2 plays", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);

        page.Find(".trove-undo-action").Click();

        var back = page.Find("[aria-label=Done]");
        Assert.Contains("Wingspan", back.TextContent, StringComparison.Ordinal);
        Assert.Contains("2 plays", back.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_shelf_opens_with_the_add_form()
    {
        shelf.Clear();
        var page = Render<BoardGames>();

        Assert.NotEmpty(page.FindAll("#add-game"));
    }

    [Fact]
    public void The_games_page_lists_its_plays_and_a_play_can_be_removed()
    {
        var page = Render<BoardGameDetail>(p => p.Add(x => x.Id, "wingspan"));

        Assert.Equal(2, page.FindAll(".trove-play").Count);
        Assert.Contains("Won by two", page.Find(".trove-play-list").TextContent, StringComparison.Ordinal);

        page.Find(".trove-play-remove").Click();

        Assert.Single(page.FindAll(".trove-play"));
        Assert.Single(shelf.RemovedPlays);
    }

    [Fact]
    public void Editing_a_games_details_saves_them()
    {
        var page = Render<BoardGameDetail>(p => p.Add(x => x.Id, "catan"));
        page.Find(".trove-game-edit").Click();

        page.Find("#edit-game-minutes").Change("90");
        page.Find(".trove-game-form").Submit();

        Assert.Equal(90, shelf.Updates.Single().Request.PlayMinutes);
        Assert.Contains("1 hr 30 min", page.Find(".trove-game-detail").TextContent, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(2, 4, "2–4 players")]
    [InlineData(1, 1, "1 player")]
    [InlineData(3, null, "3+ players")]
    [InlineData(null, 5, "Up to 5 players")]
    public void Player_counts_read_naturally(int? min, int? max, string expected) =>
        Assert.Equal(expected, GameFormat.Players(min, max));

    [Theory]
    [InlineData(45, "45 min")]
    [InlineData(60, "1 hr")]
    [InlineData(120, "2 hr")]
    [InlineData(150, "2 hr 30 min")]
    public void Play_time_reads_naturally(int minutes, string expected) =>
        Assert.Equal(expected, GameFormat.Minutes(minutes));

    internal sealed class FakeShelf : IBoardGameShelf
    {
        private static readonly DateTimeOffset Added = DateTimeOffset.Parse("2026-11-20T12:00:00Z");
        private readonly List<BoardGame> games =
        [
            new("catan", "Catan", 1995, 3, 4, 90, "Klaus Teuber", null, "Q17271", true, GameState.UpNext, null, Added, []),
            new("wingspan", "Wingspan", 2019, 1, 5, 70, "Elizabeth Hargrave", null, null, false, GameState.Done, 4.5m, Added,
                [new Play("p2", new DateOnly(2026, 11, 28), "Sam", "Won by two"), new Play("p1", new DateOnly(2026, 11, 21), null, null)]),
            new("cascadia", "Cascadia", 2021, 1, 4, 45, "Randy Flynn", null, null, false, GameState.Backlog, null, Added, []),
        ];

        private int next;

        public List<string> Lookups { get; } = [];
        public List<AddBoardGameRequest> Adds { get; } = [];
        public List<(string Id, GameState State)> Moves { get; } = [];
        public List<RateBoardGameRequest> Ratings { get; } = [];
        public List<(string Id, LogPlayRequest Request)> Plays { get; } = [];
        public List<(string Id, string PlayId)> RemovedPlays { get; } = [];
        public List<(string Id, UpdateBoardGameRequest Request)> Updates { get; } = [];
        public string? LookupError { get; set; }
        public string? AddFailure { get; set; }
        public string? RateFailure { get; set; }

        public void Clear() => games.Clear();

        public void Set(string id, GameState state) => Replace(Find(id) with { State = state });

        public Task<BoardGameShelf> GetShelfAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new BoardGameShelf([.. games]));

        public Task<BoardGame> GetAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult(Find(id));

        public Task<BoardGameLookup> LookUpAsync(string query, CancellationToken cancellationToken = default)
        {
            Lookups.Add(query);
            if (LookupError is not null)
            {
                return Task.FromResult(new BoardGameLookup([], LookupError));
            }

            return Task.FromResult(query == "Azul"
                ? new BoardGameLookup([new BoardGameMatch("Q42", "Azul", "2017 board game", 2017, 2, 4, 45, "Michael Kiesling", null, "https://www.wikidata.org/wiki/Q42")])
                : new BoardGameLookup([]));
        }

        public Task<AddBoardGameResult> AddAsync(AddBoardGameRequest request, CancellationToken cancellationToken = default)
        {
            Adds.Add(request);
            if (AddFailure is not null)
            {
                throw new ArgumentException(AddFailure);
            }

            if (games.FirstOrDefault(g => string.Equals(g.Name, request.Name, StringComparison.OrdinalIgnoreCase)) is { } existing)
            {
                return Task.FromResult(new AddBoardGameResult(existing, AlreadyAdded: true));
            }

            var game = new BoardGame($"new{++next}", request.Name!, request.Year, request.MinPlayers, request.MaxPlayers, request.PlayMinutes,
                request.Designers, request.ImageUrl, request.WikidataId, request.Owned, GameState.Backlog, null, DateTimeOffset.UtcNow, []);
            games.Add(game);
            return Task.FromResult(new AddBoardGameResult(game, AlreadyAdded: false));
        }

        public Task<BoardGame> UpdateAsync(string id, UpdateBoardGameRequest request, CancellationToken cancellationToken = default)
        {
            Updates.Add((id, request));
            return Task.FromResult(Replace(Find(id) with
            {
                Name = request.Name!, Year = request.Year, MinPlayers = request.MinPlayers, MaxPlayers = request.MaxPlayers,
                PlayMinutes = request.PlayMinutes, Designers = request.Designers, ImageUrl = request.ImageUrl, Owned = request.Owned,
            }));
        }

        public Task<BoardGame> MoveAsync(string id, MoveBoardGameRequest request, CancellationToken cancellationToken = default)
        {
            Moves.Add((id, request.State));
            return Task.FromResult(Replace(Find(id) with { State = request.State }));
        }

        public Task<BoardGame> RateAsync(string id, RateBoardGameRequest request, CancellationToken cancellationToken = default)
        {
            Ratings.Add(request);
            if (RateFailure is not null)
            {
                throw new HttpRequestException(RateFailure);
            }

            return Task.FromResult(Replace(Find(id) with { Rating = request.Rating }));
        }

        public Task<BoardGame> LogPlayAsync(string id, LogPlayRequest request, CancellationToken cancellationToken = default)
        {
            Plays.Add((id, request));
            var game = Find(id);
            var play = new Play($"play{++next}", request.PlayedOn ?? request.Today!.Value, request.Players, request.Note);
            var state = game.State is GameState.Backlog or GameState.UpNext or GameState.Skipped ? GameState.InProgress : game.State;
            return Task.FromResult(Replace(game with { State = state, Plays = [.. game.Plays.Append(play).OrderByDescending(p => p.PlayedOn)] }));
        }

        public Task<BoardGame> RemovePlayAsync(string id, string playId, CancellationToken cancellationToken = default)
        {
            RemovedPlays.Add((id, playId));
            var game = Find(id);
            return Task.FromResult(Replace(game with { Plays = [.. game.Plays.Where(p => p.Id != playId)] }));
        }

        public Task RemoveAsync(string id, CancellationToken cancellationToken = default)
        {
            games.RemoveAll(g => g.Id == id);
            return Task.CompletedTask;
        }

        private BoardGame Find(string id) => games.FirstOrDefault(g => g.Id == id) ?? throw new KeyNotFoundException("That game isn't on the shelf any more.");

        private BoardGame Replace(BoardGame game)
        {
            games[games.FindIndex(g => g.Id == game.Id)] = game;
            return game;
        }
    }
}
