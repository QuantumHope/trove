using Microsoft.Extensions.DependencyInjection;
using Trove.Core.Articles;
using Trove.Core.Books;
using Trove.Core.MoviesTv;
using Trove.Core.Playthroughs;
using Trove.UI.Pages;

namespace Trove.Tests;

public sealed class HomeTests : BunitContext
{
    private readonly PlaythroughBoardTests.FakeLibrary videos = new();
    private readonly ArticleBoardTests.FakeLibrary articles = new();
    private readonly FakeBookLibrary books = new();
    private readonly FakeMoviesTvBoard screen = new();
    private readonly FakeGameLibrary games = new();
    private readonly FakeResumeStore resume;

    public HomeTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IPlaythroughLibrary>(videos);
        Services.AddSingleton<IArticleLibrary>(articles);
        Services.AddSingleton<IBookLibrary>(books);
        Services.AddSingleton<IMoviesTvBoard>(screen);
        Services.AddSingleton<Trove.Core.Games.IGameLibrary>(games);
        Services.AddSingleton(TimeProvider.System);
        resume = Services.AddFakeResume();
    }

    [Fact]
    public void The_movies_and_tv_shelf_shows_each_show_under_way_with_its_next_episode_then_whats_up_next()
    {
        var page = Render<Home>();

        Assert.Equal(["s:severance", "s:fleabag", "m:arrival"], page.FindAll("a[data-screen]").Select(a => a.GetAttribute("data-screen")));
        var severance = page.Find("[data-screen='s:severance']");
        Assert.Equal("library/shows/severance", severance.GetAttribute("href"));
        Assert.Equal("Next: S2 E1", severance.QuerySelector(".trove-shelf-meta")!.TextContent);
        Assert.Equal("Movie · Up next", page.Find("[data-screen='m:arrival'] .trove-shelf-meta").TextContent);
    }

    [Fact]
    public void The_games_shelf_shows_games_in_progress_then_up_next()
    {
        var page = Render<Home>();

        Assert.Equal(["hades", "zelda"], page.FindAll("a[data-vgame]").Select(a => a.GetAttribute("data-vgame")));
        Assert.Contains("In progress · 12.5 h played", page.Find("[data-vgame=hades]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Up next", page.Find("[data-vgame=zelda]").TextContent, StringComparison.Ordinal);
        Assert.Equal("library/games", page.Find("[data-vgame=hades]").GetAttribute("href"));
    }

    [Fact]
    public void Each_shelf_shows_what_is_under_way_and_up_next()
    {
        videos.Start("a", WatchState.InProgress, null);
        var page = Render<Home>();

        var video = page.Find("[data-video=a]");
        Assert.Equal("library/youtube/watch/a", video.GetAttribute("href"));
        Assert.Contains("In progress", video.TextContent, StringComparison.Ordinal);

        // The saved link is Up next; the new feed post isn't on the shelf until it's sorted.
        Assert.Equal("library/articles/read/saved", page.Find("[data-article=saved]").GetAttribute("href"));
        Assert.Contains("Up next", page.Find("[data-article=saved]").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("[data-article=feed]"));

        // Books: the one in progress first, then the one up next; finished and new ones stay off the shelf.
        Assert.Equal(["dune", "kings"], page.FindAll("a[data-book]").Select(a => a.GetAttribute("data-book")));
        Assert.Contains("In progress · Frank Herbert", page.Find("[data-book=dune]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void The_shelves_say_where_you_stopped_from_cora()
    {
        videos.Start("a", WatchState.InProgress, null);
        resume.Put(new Trove.Core.Resume.ResumePoint(Trove.Core.Resume.ResumeKind.Playthrough, "a", Trove.Core.Resume.ResumeUnit.Seconds, 3_730, DateTimeOffset.UtcNow, "phone"));
        resume.Put(new Trove.Core.Resume.ResumePoint(Trove.Core.Resume.ResumeKind.Book, "dune", Trove.Core.Resume.ResumeUnit.Page, 112, DateTimeOffset.UtcNow, "phone"));
        var page = Render<Home>();

        page.WaitForAssertion(() => Assert.Contains("Resume at 1:02:10", page.Find("[data-video=a]").TextContent, StringComparison.Ordinal));
        Assert.Contains("Page 112 · Frank Herbert", page.Find("[data-book=dune]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void A_shelf_with_nothing_on_it_says_how_to_fill_it()
    {
        var page = Render<Home>();

        Assert.Empty(page.FindAll("[data-video]"));
        var empty = page.Find(".trove-shelf-empty");
        Assert.Contains("Sort new videos to fill this shelf", empty.TextContent, StringComparison.Ordinal);
        Assert.Equal("library/youtube", empty.QuerySelector("a")!.GetAttribute("href"));
    }

    [Fact]
    public void One_shelf_failing_leaves_the_other()
    {
        videos.LoadFailure = "The Trove module is turned off in CORA (Admin → Modules).";
        var page = Render<Home>();

        Assert.Contains("turned off in CORA", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);
        Assert.NotNull(page.Find("[data-article=saved]"));
    }

    [Fact]
    public void The_shelves_show_before_the_spots_arrive()
    {
        resume.ListGate = new TaskCompletionSource();
        resume.Put(new Trove.Core.Resume.ResumePoint(Trove.Core.Resume.ResumeKind.Book, "dune", Trove.Core.Resume.ResumeUnit.Page, 112, DateTimeOffset.UtcNow, "phone"));

        var page = Render<Home>();

        Assert.Contains("In progress · Frank Herbert", page.Find("[data-book=dune]").TextContent, StringComparison.Ordinal);

        page.InvokeAsync(() => resume.ListGate.SetResult());
        page.WaitForAssertion(() => Assert.Contains("Page 112 · Frank Herbert", page.Find("[data-book=dune]").TextContent, StringComparison.Ordinal));
    }
}

public sealed class StatusWordTests
{
    [Fact]
    public void Both_kinds_use_the_same_five_words()
    {
        Assert.Equal(["Backlog", "Up next", "In progress", "Done", "Skipped"],
            [WatchState.New.Label(), WatchState.WatchNext.Label(), WatchState.InProgress.Label(), WatchState.Done.Label(), WatchState.Ignored.Label()]);
        Assert.Equal(["Backlog", "Up next", "In progress", "Done", "Skipped"],
            [ReadState.New.Label(), ReadState.ReadNext.Label(), ReadState.Reading.Label(), ReadState.Done.Label(), ReadState.Ignored.Label()]);
    }

    [Fact]
    public void The_next_step_moves_one_column_on_and_done_has_none()
    {
        Assert.Equal((WatchState.WatchNext, "Up next"), WatchState.New.Forward());
        Assert.Equal((WatchState.InProgress, "Start"), WatchState.WatchNext.Forward());
        Assert.Equal((WatchState.Done, "Mark done"), WatchState.InProgress.Forward());
        Assert.Equal((WatchState.New, "Restore"), WatchState.Ignored.Forward());
        Assert.Null(WatchState.Done.Forward());
        Assert.Equal((ReadState.ReadNext, "Up next"), ReadState.New.Forward());
        Assert.Null(ReadState.Done.Forward());
    }
}
