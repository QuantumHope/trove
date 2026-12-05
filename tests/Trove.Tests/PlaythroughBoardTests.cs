using Microsoft.Extensions.DependencyInjection;
using Trove.Core.Playthroughs;
using Trove.UI.Pages;

namespace Trove.Tests;

public sealed class PlaythroughBoardTests : BunitContext
{
    private readonly FakeLibrary library = new();

    public PlaythroughBoardTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<IPlaythroughLibrary>(library);
    }

    [Fact]
    public void Moving_to_done_asks_for_a_rating_first()
    {
        var page = Render<Playthroughs>();

        MoveFromMenu(page, "a", WatchState.Done);

        Assert.Empty(library.Moves);
        Assert.Contains("Rate it", page.Find("[role=dialog]").TextContent, StringComparison.Ordinal);

        page.Find("[role=dialog] .trove-stars").Click(new Microsoft.AspNetCore.Components.Web.MouseEventArgs { OffsetX = 90 });
        page.FindAll("[role=dialog] button").Single(b => b.TextContent == "Save").Click();

        Assert.Equal(("a", new MoveRequest(WatchState.Done, 3.75m)), library.Moves.Single());
        Assert.Empty(page.FindAll("[role=dialog]"));
        Assert.Contains("Watched", page.Find("[data-video=a]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void No_rating_marks_it_done_unrated_and_cancel_leaves_it_alone()
    {
        var page = Render<Playthroughs>();

        MoveFromMenu(page, "a", WatchState.Done);
        page.FindAll("[role=dialog] button").Single(b => b.TextContent == "Cancel").Click();
        Assert.Empty(library.Moves);

        MoveFromMenu(page, "a", WatchState.Done);
        page.FindAll("[role=dialog] button").Single(b => b.TextContent == "No rating").Click();
        Assert.Equal(("a", new MoveRequest(WatchState.Done, null)), library.Moves.Single());
    }

    [Fact]
    public void Other_moves_happen_straight_away_and_stars_show_in_progress()
    {
        var page = Render<Playthroughs>();

        MoveFromMenu(page, "a", WatchState.InProgress);

        Assert.Equal(("a", new MoveRequest(WatchState.InProgress, null)), library.Moves.Single());
        Assert.NotNull(page.Find("[data-video=a] [role=slider]"));
        Assert.Equal("library/youtube/watch/a", page.Find("[data-video=a] .trove-video-title").GetAttribute("href"));
        page.Find("[data-video=a] .trove-menu-button").Click();
        Assert.Equal("https://www.youtube.com/watch?v=a",
            page.FindAll("[data-video=a] [role=menuitem]").Single(i => i.TextContent.Contains("Open on YouTube", StringComparison.Ordinal)).GetAttribute("href"));
    }

    [Fact]
    public void The_next_step_is_one_button_and_up_next_offers_watch()
    {
        var page = Render<Playthroughs>();

        var forward = page.Find("[data-video=a] .trove-row-forward");
        Assert.Equal("Up next", forward.TextContent.Trim());
        forward.Click();

        Assert.Equal(("a", new MoveRequest(WatchState.WatchNext, null)), library.Moves.Single());
        var watch = page.Find("[data-video=a] .trove-row-forward");
        Assert.Equal("Watch", watch.TextContent.Trim());
        Assert.Equal("library/youtube/watch/a", watch.GetAttribute("href"));
        Assert.Contains("Moved UNCHARTED 1", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
        Assert.Contains("to Up next", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Skip_is_one_tap_and_undo_puts_it_back()
    {
        var page = Render<Playthroughs>();

        page.Find("[data-video=a] .trove-row-skip").Click();
        Assert.Equal(("a", new MoveRequest(WatchState.Ignored, null)), library.Moves.Single());
        Assert.Contains("Skipped UNCHARTED 1", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);

        page.FindAll(".trove-undo button").Single(b => b.TextContent == "Undo").Click();

        Assert.Equal(("a", new MoveRequest(WatchState.New, null)), library.Moves[^1]);
        Assert.Empty(page.FindAll(".trove-undo"));
        Assert.NotNull(page.Find("[data-video=a] .trove-row-skip"));
    }

    [Fact]
    public void Undo_after_rating_puts_back_the_old_column_and_stars()
    {
        library.Start("a", WatchState.InProgress, 2.5m);
        var page = Render<Playthroughs>();

        var forward = page.Find("[data-video=a] .trove-row-forward");
        Assert.Equal("Mark done", forward.TextContent.Trim());
        forward.Click();
        page.Find("[role=dialog] .trove-stars").Click(new Microsoft.AspNetCore.Components.Web.MouseEventArgs { OffsetX = 90 });
        page.FindAll("[role=dialog] button").Single(b => b.TextContent == "Save").Click();
        page.FindAll(".trove-undo button").Single(b => b.TextContent == "Undo").Click();

        Assert.Equal(WatchState.InProgress, library.Video("a").State);
        Assert.Equal(2.5m, library.Video("a").Rating);
    }

    [Fact]
    public void The_menu_leaves_out_the_column_it_is_in_and_what_the_buttons_offer()
    {
        var page = Render<Playthroughs>();

        page.Find("[data-video=a] .trove-menu-button").Click();
        var moves = page.FindAll("[data-video=a] [data-move]").Select(i => i.GetAttribute("data-move")).ToList();

        Assert.Equal([nameof(WatchState.InProgress), nameof(WatchState.Done)], moves);
        Assert.Equal("true", page.Find("[data-video=a] .trove-menu-button").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void Undo_back_to_done_keeps_the_day_it_was_watched()
    {
        var watched = new DateOnly(2026, 11, 1);
        library.Start("a", WatchState.Done, 4m, watched);
        var page = Render<Playthroughs>();

        MoveFromMenu(page, "a", WatchState.InProgress);
        page.FindAll(".trove-undo button").Single(b => b.TextContent == "Undo").Click();

        Assert.Equal(WatchState.Done, library.Video("a").State);
        Assert.Equal(watched, library.Video("a").WatchedOn);
    }

    [Fact]
    public void Undo_from_done_to_a_column_without_stars_clears_the_new_rating()
    {
        var page = Render<Playthroughs>();

        MoveFromMenu(page, "a", WatchState.Done);
        page.Find("[role=dialog] .trove-stars").Click(new Microsoft.AspNetCore.Components.Web.MouseEventArgs { OffsetX = 90 });
        page.FindAll("[role=dialog] button").Single(b => b.TextContent == "Save").Click();
        page.FindAll(".trove-undo button").Single(b => b.TextContent == "Undo").Click();

        Assert.Equal(WatchState.New, library.Video("a").State);
        Assert.Null(library.Video("a").Rating);
    }

    [Fact]
    public void The_menu_moves_with_arrow_keys_from_its_script()
    {
        var page = Render<Playthroughs>();

        page.Find("[data-video=a] .trove-menu-button").Click();

        Assert.Single(JSInterop.Invocations, i => i.Identifier == "attach");
    }

    private static void MoveFromMenu(IRenderedComponent<Playthroughs> page, string id, WatchState to)
    {
        page.Find($"[data-video={id}] .trove-menu-button").Click();
        page.Find($"[data-video={id}] [data-move={to}]").Click();
    }

    [Fact]
    public void A_board_that_fails_to_load_says_why_and_tries_again()
    {
        library.LoadFailure = "The Trove module is turned off in CORA (Admin → Modules).";
        var page = Render<Playthroughs>();

        Assert.Contains("turned off in CORA", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);

        library.LoadFailure = null;
        page.FindAll("button").Single(b => b.TextContent == "Try again").Click();

        Assert.NotNull(page.Find("[data-video=a]"));
    }

    [Fact]
    public void Without_a_key_the_board_points_to_cora()
    {
        library.HasApiKey = false;
        var page = Render<Playthroughs>();

        Assert.Equal("/admin/modules", page.FindAll("a").Single(a => a.TextContent == "Open CORA").GetAttribute("href"));
    }

    internal sealed class FakeLibrary : IPlaythroughLibrary
    {
        public string? LoadFailure { get; set; }

        public bool HasApiKey { get; set; } = true;

        private readonly Dictionary<string, Playthrough> videos = new()
        {
            ["a"] = new("a", "UNCHARTED 1 DRAKE'S FORTUNE Gameplay Walkthrough FULL GAME", "MKIceAndFire", DateTimeOffset.UtcNow.AddDays(-400),
                TimeSpan.FromHours(6), "", 1_000_000, WatchState.New, null, null),
        };

        public List<(string, MoveRequest)> Moves { get; } = [];

        /// <summary>When set, a move waits on it, like a slow network.</summary>
        public TaskCompletionSource? MoveGate { get; set; }

        public string? MoveFailure { get; set; }

        public Playthrough Video(string id) => videos[id];

        public void Start(string id, WatchState state, decimal? rating, DateOnly? watchedOn = null) =>
            videos[id] = videos[id] with { State = state, Rating = rating, WatchedOn = watchedOn };

        public Task<PlaythroughBoard> GetBoardAsync(CancellationToken cancellationToken = default) =>
            LoadFailure is { } failure
                ? Task.FromException<PlaythroughBoard>(new HttpRequestException(failure))
                : Task.FromResult(new PlaythroughBoard([.. videos.Values], new SyncStatus(HasApiKey, ["@MKIceAndFire"], DateTimeOffset.UtcNow, null)));

        public async Task<Playthrough> MoveAsync(string videoId, MoveRequest request, CancellationToken cancellationToken = default)
        {
            Moves.Add((videoId, request with { Today = null }));
            Assert.NotNull(request.Today);
            if (MoveGate is { } gate)
            {
                await gate.Task;
            }

            if (MoveFailure is not null)
            {
                throw new HttpRequestException(MoveFailure);
            }

            var v = videos[videoId];
            var (state, rating, watched) = PlaythroughRules.Move(v.State, v.Rating, v.WatchedOn, request, request.Today.Value);
            return videos[videoId] = v with { State = state, Rating = rating, WatchedOn = watched };
        }

        public Task<Playthrough> RateAsync(string videoId, decimal? rating, CancellationToken cancellationToken = default) =>
            Task.FromResult(videos[videoId] = videos[videoId] with { Rating = rating });

        public Task<SyncStatus> SyncAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new SyncStatus(true, ["@MKIceAndFire"], DateTimeOffset.UtcNow, null));
    }
}
