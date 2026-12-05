using Microsoft.Extensions.DependencyInjection;
using Trove.Core.Games;
using Trove.UI.Pages;

namespace Trove.Tests;

public sealed class GameBoardTests : BunitContext
{
    private readonly FakeGameLibrary library = new();

    public GameBoardTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<IGameLibrary>(library);
    }

    private static DateOnly Today => DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);

    internal static VideoGame Typed(string id, string name, VideoGameState? state, bool owned = true) =>
        new(id, name, null, null, owned, state, null, null, 0, 0, null, false, FakeGameLibrary.Added, true);

    internal static VideoGame Steam(string id, string name, int app, VideoGameState? state, int minutes = 0, bool pulledIn = false) =>
        new(id, name, app, $"https://cdn.akamai.steamstatic.com/steam/apps/{app}/header.jpg", true, state, null, null, minutes, 0, null, pulledIn,
            FakeGameLibrary.Added, true);

    [Fact]
    public void The_board_shows_games_with_a_state_and_leaves_the_steam_shelf_out()
    {
        var page = Render<Games>();

        var hades = page.Find("[data-vgame=hades]");
        Assert.Contains("Hades", page.Find("[aria-label='In progress']").TextContent, StringComparison.Ordinal);
        Assert.Contains("12.5 h played", hades.TextContent, StringComparison.Ordinal);
        Assert.Contains("From Steam: you played it", hades.TextContent, StringComparison.Ordinal);
        Assert.Equal("https://cdn.akamai.steamstatic.com/steam/apps/1145360/header.jpg", hades.QuerySelector("img")!.GetAttribute("src"));
        Assert.Empty(page.FindAll("[data-vgame=celeste]"));
        Assert.Contains("3", page.Find(".trove-steam-link .trove-count").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void A_game_with_no_art_or_art_that_wont_load_shows_its_initials()
    {
        var page = Render<Games>();

        Assert.Equal("TK", page.Find("[data-vgame=zelda] .trove-vgame-initials").TextContent);

        page.Find("[data-vgame=hades] img").TriggerEvent("onerror", EventArgs.Empty);
        Assert.Equal("H", page.Find("[data-vgame=hades] .trove-vgame-initials").TextContent);
    }

    [Fact]
    public void Marking_done_asks_for_a_rating_records_today_and_can_be_undone()
    {
        var page = Render<Games>();

        page.Find("[data-vgame=hades] .trove-vgame-forward").Click();
        Assert.Empty(library.Moves);
        page.Find(".trove-dialog .trove-stars").KeyDown("End");
        page.Find("[role=dialog] .is-primary").Click();

        Assert.Equal(("hades", VideoGameState.Done, Today), library.Moves.Single());
        Assert.Equal(5m, library.Ratings.Single().Rating);
        var done = page.Find("[aria-label=Done]");
        Assert.Contains("Hades", done.TextContent, StringComparison.Ordinal);
        Assert.Contains($"Finished {Trove.UI.Playthroughs.VideoFormat.Day(Today)}", done.TextContent, StringComparison.Ordinal);
        Assert.Contains("Finished Hades, 5 stars", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);

        page.Find(".trove-undo-action").Click();
        Assert.Equal(VideoGameState.InProgress, library.Moves[^1].State);
        Assert.Contains("Hades", page.Find("[aria-label='In progress']").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void A_steam_game_goes_back_to_the_steam_shelf_instead_of_being_removed()
    {
        var page = Render<Games>();
        page.Find("[data-vgame=hades] .trove-menu-button").Click();

        Assert.Empty(page.FindAll("[data-vgame=hades] .trove-vgame-remove"));
        page.Find("[data-vgame=hades] .trove-vgame-shelve").Click();

        Assert.Equal(("hades", (VideoGameState?)null, (DateOnly?)Today), library.Moves.Single());
        Assert.Empty(page.FindAll("[data-vgame=hades]"));
        Assert.Contains("Hades is back on the Steam shelf", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);

        page.Find(".trove-undo-action").Click();
        Assert.Contains("Hades", page.Find("[aria-label='In progress']").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void A_typed_game_goes_to_the_backlog_on_the_wishlist_unless_you_own_it()
    {
        var page = Render<Games>();
        page.Find(".trove-add-open").Click();

        page.Find("#add-vgame-name").Input("  Balatro ");
        page.Find(".trove-add-vgame form").Submit();

        Assert.Equal(new AddVideoGameRequest("Balatro", false, null), library.Adds.Single());
        var row = page.Find("[data-vgame=new1]");
        Assert.Contains("is-wishlist", row.ClassList);
        Assert.Equal("Wishlist", row.QuerySelector(".trove-game-wishlist")!.TextContent);
        Assert.Contains("Balatro", page.Find("[aria-label=Backlog]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Added Balatro to your wishlist", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("#add-vgame"));

        page.Find(".trove-undo-action").Click();
        Assert.Equal("new1", library.Removed.Single());
        Assert.Empty(page.FindAll("[data-vgame=new1]"));
    }

    [Fact]
    public void A_picture_link_that_isnt_a_web_address_is_refused_with_the_name_kept()
    {
        var page = Render<Games>();
        page.Find(".trove-add-open").Click();

        page.Find("#add-vgame-name").Input("Balatro");
        page.Find("#add-vgame-image").Input("balatro.png");
        page.Find(".trove-add-vgame form").Submit();

        Assert.Empty(library.Adds);
        Assert.Contains("https://", page.Find(".trove-add-vgame [role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Equal("Balatro", page.Find("#add-vgame-name").GetAttribute("value"));
    }

    [Fact]
    public void Removing_a_typed_game_can_be_undone_with_its_column()
    {
        var page = Render<Games>();
        page.Find("[data-vgame=zelda] .trove-menu-button").Click();

        page.Find("[data-vgame=zelda] .trove-vgame-remove").Click();
        Assert.Empty(page.FindAll("[data-vgame=zelda]"));

        page.Find(".trove-undo-action").Click();

        Assert.Equal("Tears of the Kingdom", library.Adds.Single().Name);
        Assert.Contains("Tears of the Kingdom", page.Find("[aria-label='Up next']").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Undo_after_remove_leaves_a_game_of_the_same_name_that_arrived_meanwhile_alone()
    {
        var page = Render<Games>();
        page.Find("[data-vgame=zelda] .trove-menu-button").Click();
        page.Find("[data-vgame=zelda] .trove-vgame-remove").Click();

        // Steam brings in a game with the same name before Undo is pressed.
        library.Seed(Steam("totk", "Tears of the Kingdom", 1, VideoGameState.Backlog));
        page.Find(".trove-undo-action").Click();

        Assert.Empty(library.Moves);
        Assert.Empty(library.Ratings);
        Assert.Contains("already here", page.Markup, StringComparison.Ordinal);
        Assert.Contains("Tears of the Kingdom", page.Find("[aria-label=Backlog]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void The_filter_shows_every_game_the_owned_ones_or_the_wishlist()
    {
        var page = Render<Games>();

        page.Find("[data-filter=Wishlist]").Click();
        Assert.NotEmpty(page.FindAll("[data-vgame=silksong]"));
        Assert.Empty(page.FindAll("[data-vgame=hades]"));

        page.Find("[data-filter=Owned]").Click();
        Assert.Empty(page.FindAll("[data-vgame=silksong]"));
        Assert.NotEmpty(page.FindAll("[data-vgame=zelda]"));
    }

    [Fact]
    public void Rating_comes_only_with_a_game_in_progress_or_done()
    {
        var page = Render<Games>();

        page.Find("[data-vgame=zelda] .trove-menu-button").Click();
        Assert.Empty(page.FindAll("[data-vgame=zelda] .trove-vgame-rate"));

        page.Find("[data-vgame=hades] .trove-menu-button").Click();
        page.Find("[data-vgame=hades] .trove-vgame-rate").Click();
        page.Find(".trove-dialog .trove-stars").KeyDown("End");
        page.Find("[role=dialog] .is-primary").Click();

        Assert.Equal(("hades", (decimal?)5m), library.Ratings.Single());
        Assert.Empty(library.Moves);
        Assert.Contains("Rated Hades 5 stars", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_board_without_steam_offers_to_connect_it()
    {
        library.Clear();
        library.Disconnect();
        var page = Render<Games>();

        var start = page.Find(".trove-vgame-start");
        Assert.Contains("Connect Steam", start.TextContent, StringComparison.Ordinal);
        Assert.Equal("library/games/steam", start.QuerySelector("a")!.GetAttribute("href"));
    }

    [Fact]
    public void A_board_that_doesnt_load_says_why_and_offers_another_try()
    {
        library.LoadFailure = "CORA didn't answer.";
        var page = Render<Games>();

        Assert.Contains("CORA didn't answer.", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);
        library.LoadFailure = null;
        page.Find("[role=alert] button").Click();
        Assert.NotEmpty(page.FindAll("[data-vgame=hades]"));
    }
}

public sealed class SteamShelfTests : BunitContext
{
    private readonly FakeGameLibrary library = new();

    public SteamShelfTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<IGameLibrary>(library);
    }

    private static DateOnly Today => DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);

    private static IEnumerable<string?> Order(IRenderedComponent<SteamGames> page) =>
        page.FindAll("[data-steam]").Select(li => li.GetAttribute("data-steam"));

    [Fact]
    public void Every_steam_game_shows_most_played_first_and_those_on_the_board_say_where()
    {
        var page = Render<SteamGames>();

        Assert.Equal(["celeste", "hades", "outer"], Order(page));
        Assert.Equal("On board: In progress", page.Find("[data-steam=hades] .trove-steam-on-board").TextContent);
        Assert.Contains("20 h played", page.Find("[data-steam=celeste]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Hope", page.Find(".trove-steam-profile").TextContent, StringComparison.Ordinal);
        Assert.Contains("3 games", page.Find(".trove-steam-profile").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void The_shelf_sorts_by_when_played_and_by_name_and_hides_games_on_the_board()
    {
        var page = Render<SteamGames>();

        page.Find("[data-sort=RecentlyPlayed]").Click();
        Assert.Equal(["hades", "celeste", "outer"], Order(page));

        page.Find("[data-sort=Name]").Click();
        Assert.Equal(["celeste", "hades", "outer"], Order(page));

        page.Find("[data-filter=OffBoard]").Click();
        Assert.Equal(["celeste", "outer"], Order(page));
    }

    [Fact]
    public void Search_narrows_the_shelf_and_says_when_nothing_matches()
    {
        var page = Render<SteamGames>();

        page.Find("#steam-search").Input("wilds");
        Assert.Equal(["outer"], Order(page));

        page.Find("#steam-search").Input("zzz");
        Assert.Contains("No games match “zzz”.", page.Find(".trove-shelf-empty").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Add_puts_a_game_in_the_backlog_and_undo_sends_it_back()
    {
        var page = Render<SteamGames>();

        page.Find("[data-steam=celeste] .trove-steam-add").Click();

        Assert.Equal(("celeste", VideoGameState.Backlog, (DateOnly?)Today), library.Moves.Single());
        Assert.Equal("On board: Backlog", page.Find("[data-steam=celeste] .trove-steam-on-board").TextContent);
        Assert.Contains("Added Celeste to Backlog", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);

        page.Find("button.trove-undo-action").Click();
        Assert.Null(library.Moves[^1].State);
        Assert.NotNull(page.Find("[data-steam=celeste] .trove-steam-add"));
    }

    [Fact]
    public void The_menu_puts_a_game_straight_into_up_next_or_in_progress()
    {
        var page = Render<SteamGames>();
        page.Find("[data-steam=outer] .trove-menu-button").Click();

        page.Find($"[data-steam=outer] [data-move={VideoGameState.UpNext}]").Click();

        Assert.Equal(VideoGameState.UpNext, library.Moves.Single().State);
        Assert.Equal("On board: Up next", page.Find("[data-steam=outer] .trove-steam-on-board").TextContent);
    }

    [Fact]
    public void Sync_now_reads_steam_and_says_what_changed()
    {
        var page = Render<SteamGames>();

        page.Find(".trove-steam-sync").Click();

        Assert.Equal(1, library.Syncs);
        Assert.Contains("2 new games, 1 moved to In progress", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void A_failed_sync_shows_steams_reason()
    {
        library.Status = library.Status with { LastError = "Steam refused the key." };
        var page = Render<SteamGames>();

        Assert.Contains("Steam refused the key.", page.Find(".trove-steam-error").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Not_connected_it_asks_for_the_profile_and_connects()
    {
        library.Disconnect();
        var page = Render<SteamGames>();

        Assert.Empty(page.FindAll("[data-steam]"));
        page.Find("#steam-profile").Input(" https://steamcommunity.com/id/hope ");
        page.Find(".trove-steam-connect input[type=checkbox]").Change(false);
        page.Find(".trove-steam-connect").Submit();

        Assert.Equal(new ConnectSteamRequest("https://steamcommunity.com/id/hope", false), library.Connects.Single());
        Assert.Equal(["celeste", "hades", "outer"], Order(page));
        Assert.Contains("Connected Hope", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void A_profile_steam_wont_read_says_why_and_keeps_what_was_pasted()
    {
        library.Disconnect();
        library.ConnectError = "Steam didn't share this profile's games. Set Game details to Public on Steam, or use a key made on the same Steam account.";
        var page = Render<SteamGames>();

        page.Find("#steam-profile").Input("hope");
        page.Find(".trove-steam-connect").Submit();

        Assert.Contains("Set Game details to Public", page.Find(".trove-steam-connect [role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Equal("hope", page.Find("#steam-profile").GetAttribute("value"));
    }

    [Fact]
    public void Without_a_key_connecting_waits_and_says_where_the_key_goes()
    {
        library.Disconnect();
        library.Status = library.Status with { KeySet = false };
        var page = Render<SteamGames>();

        Assert.True(page.Find(".trove-steam-connect-submit").HasAttribute("disabled"));
        Assert.Equal("/admin/modules", page.Find(".trove-steam-nokey a").GetAttribute("href"));

        library.Status = library.Status with { CanSetKey = false };
        var other = Render<SteamGames>();
        Assert.Contains("Ask CORA's admin", other.Find(".trove-steam-nokey").TextContent, StringComparison.Ordinal);
        Assert.Empty(other.FindAll(".trove-steam-nokey a"));
    }
}
