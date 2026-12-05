using Microsoft.Extensions.DependencyInjection;
using Trove.Core.Playthroughs;
using Trove.Core.Resume;
using Trove.UI.Pages;
using Trove.UI.Resume;

namespace Trove.Tests;

public sealed class WatchTests : BunitContext
{
    private const string Player = "./_content/Trove.UI/player.js";

    private readonly PlaythroughBoardTests.FakeLibrary library = new();
    private readonly BunitJSModuleInterop module;
    private readonly FakeResumeStore resume;

    public WatchTests()
    {
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<IPlaythroughLibrary>(library);
        resume = Services.AddFakeResume();
        module = JSInterop.SetupModule(Player);
        module.Mode = JSRuntimeMode.Loose;
        module.Setup<BrowserSpot?>("localPoint", _ => true).SetResult(null);
    }

    private IRenderedComponent<Watch> Open(string id = "a") => Render<Watch>(p => p.Add(w => w.VideoId, id));

    [Fact]
    public void The_player_waits_for_play_and_youtube_is_always_a_tap_away()
    {
        var page = Open();

        Assert.Contains("UNCHARTED 1", page.Find("h1").TextContent, StringComparison.Ordinal);
        Assert.NotNull(page.Find(".trove-player-poster"));
        Assert.DoesNotContain(module.Invocations, i => i.Identifier == "mount");
        Assert.Contains(page.FindAll("a"), a => a.GetAttribute("href") == "https://www.youtube.com/watch?v=a" && a.GetAttribute("target") == "_blank");
    }

    [Fact]
    public void A_saved_spot_shows_on_the_play_button()
    {
        module.Setup<BrowserSpot?>("localPoint", _ => true).SetResult(new BrowserSpot(3_725, 0));
        var page = Open();

        page.WaitForAssertion(() => Assert.Contains("Pick up at 1:02:05", page.Find(".trove-player-hint").TextContent, StringComparison.Ordinal));

        // The player starts where the button said.
        page.Find(".trove-player-poster").Click();
        Assert.Equal(3_725, module.Invocations.Single(i => i.Identifier == "mount").Arguments[2]);
    }

    [Fact]
    public void A_spot_in_the_last_half_minute_starts_from_the_top()
    {
        module.Setup<BrowserSpot?>("localPoint", _ => true).SetResult(new BrowserSpot(int.MaxValue / 2, 0));
        var page = Open();

        page.Find(".trove-player-poster").Click();

        Assert.Equal(0, module.Invocations.Single(i => i.Identifier == "mount").Arguments[2]);
    }

    [Fact]
    public void Pressing_play_loads_the_player_and_starting_moves_it_to_in_progress_with_undo()
    {
        var page = Open();

        page.Find(".trove-player-poster").Click();
        Assert.Single(module.Invocations, i => i.Identifier == "mount");
        Assert.Empty(page.FindAll(".trove-player-poster"));

        page.InvokeAsync(() => page.Instance.OnPlaying());
        Assert.Equal(("a", new MoveRequest(WatchState.InProgress, null)), library.Moves.Single());
        Assert.Contains("Moved to In progress", page.Find(".trove-viewer-moved").TextContent, StringComparison.Ordinal);

        page.Find(".trove-viewer-moved button").Click();
        Assert.Equal(("a", new MoveRequest(WatchState.New, null)), library.Moves[1]);

        // The undo sticks: playing again after a pause or seek doesn't move it back.
        page.InvokeAsync(() => page.Instance.OnPlaying());
        Assert.Equal(2, library.Moves.Count);
        Assert.Empty(page.FindAll(".trove-viewer-moved"));
    }

    [Theory]
    [InlineData(150, "only plays on YouTube")]
    [InlineData(101, "only plays on YouTube")]
    [InlineData(100, "can't find this video")]
    [InlineData(5, "couldn't play this here")]
    public void A_video_the_player_cant_show_says_why_and_offers_youtube(int code, string says)
    {
        var page = Open();
        page.Find(".trove-player-poster").Click();

        page.InvokeAsync(() => page.Instance.OnPlayerError(code));

        var panel = page.Find(".trove-player-blocked");
        Assert.Contains(says, panel.TextContent, StringComparison.Ordinal);
        Assert.Equal("https://www.youtube.com/watch?v=a", panel.QuerySelector("a")!.GetAttribute("href"));
    }

    [Fact]
    public void Mark_done_asks_for_a_rating_and_forgets_the_saved_spot()
    {
        var page = Open();

        page.Find(".trove-viewer-actions .is-primary").Click();
        page.Find("[role=dialog] .is-quiet + button").Click();

        Assert.Equal(("a", new MoveRequest(WatchState.Done, null)), library.Moves.Single());
        Assert.Contains("Watched", page.Find(".trove-viewer-state").TextContent, StringComparison.Ordinal);
        Assert.Single(module.Invocations, i => i.Identifier == "forget");
    }

    [Fact]
    public void Mark_done_stops_the_players_reports_before_the_move()
    {
        library.MoveGate = new TaskCompletionSource();
        var page = Open();
        page.Find(".trove-player-poster").Click();

        page.Find(".trove-viewer-actions .is-primary").Click();
        page.Find("[role=dialog] .is-quiet + button").Click();

        // The move is on its way: the player has stopped, and a report that was already sent doesn't save.
        Assert.Contains(JSInterop.Invocations, i => i.Identifier == "finish");
        page.InvokeAsync(() => page.Instance.OnPosition(1_234));
        Assert.Empty(resume.Saves);

        page.InvokeAsync(() => library.MoveGate.SetResult());
        page.WaitForAssertion(() => Assert.Contains("Watched", page.Find(".trove-viewer-state").TextContent, StringComparison.Ordinal));
        Assert.DoesNotContain(JSInterop.Invocations, i => i.Identifier == "carryOn");
    }

    [Fact]
    public void Mark_done_that_didnt_save_keeps_the_spot_again()
    {
        library.MoveFailure = "CORA is restarting.";
        var page = Open();
        page.Find(".trove-player-poster").Click();

        page.Find(".trove-viewer-actions .is-primary").Click();
        page.Find("[role=dialog] .is-quiet + button").Click();

        Assert.Contains("didn't save", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Contains(JSInterop.Invocations, i => i.Identifier == "carryOn");
        page.InvokeAsync(() => page.Instance.OnPosition(1_234));
        Assert.Single(resume.Saves);
    }

    [Fact]
    public void The_end_of_the_video_offers_mark_done()
    {
        var page = Open();
        page.Find(".trove-player-poster").Click();

        page.InvokeAsync(() => page.Instance.OnEnded());

        Assert.Contains("end of the video", page.Find(".trove-viewer-note").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unknown_video_says_so()
    {
        var page = Open("zzz");

        Assert.Contains("isn't on your board", page.Find("h1").TextContent, StringComparison.Ordinal);
    }
    [Fact]
    public void A_newer_spot_from_another_device_wins_and_says_where_it_came_from()
    {
        resume.Put(new ResumePoint(ResumeKind.Playthrough, "a", ResumeUnit.Seconds, 3_730, DateTimeOffset.UtcNow, "phone"));
        module.Setup<BrowserSpot?>("localPoint", _ => true).SetResult(new BrowserSpot(600, DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeMilliseconds()));
        var page = Open();

        page.WaitForAssertion(() => Assert.Equal("Pick up at 1:02:10 · from your phone", page.Find(".trove-player-hint").TextContent.Trim()));
        Assert.Empty(resume.Saves);
        // From the list, which has a copy for offline, not the item's own route.
        Assert.Equal(0, resume.SingleReads);

        page.Find(".trove-player-poster").Click();
        Assert.Equal(3_730, module.Invocations.Single(i => i.Identifier == "mount").Arguments[2]);
    }

    [Fact]
    public void The_video_shows_before_the_spot_arrives()
    {
        resume.ListGate = new TaskCompletionSource();
        resume.Put(new ResumePoint(ResumeKind.Playthrough, "a", ResumeUnit.Seconds, 3_730, DateTimeOffset.UtcNow, "phone"));
        var page = Open();

        Assert.Contains("UNCHARTED 1", page.Find("h1").TextContent, StringComparison.Ordinal);
        Assert.StartsWith("Play", page.Find(".trove-player-hint").TextContent.Trim(), StringComparison.Ordinal);

        page.InvokeAsync(() => resume.ListGate.SetResult());
        page.WaitForAssertion(() => Assert.StartsWith("Pick up at 1:02:10", page.Find(".trove-player-hint").TextContent.Trim(), StringComparison.Ordinal));
    }

    [Fact]
    public void A_newer_spot_in_this_browser_wins_and_goes_to_cora()
    {
        var at = DateTimeOffset.UtcNow.AddMinutes(-2);
        resume.Put(new ResumePoint(ResumeKind.Playthrough, "a", ResumeUnit.Seconds, 60, at.AddHours(-1), "phone"));
        module.Setup<BrowserSpot?>("localPoint", _ => true).SetResult(new BrowserSpot(900, at.ToUnixTimeMilliseconds()));
        var page = Open();

        page.WaitForAssertion(() => Assert.Equal("Pick up at 15:00", page.Find(".trove-player-hint").TextContent.Trim()));
        var (kind, id, request) = resume.Saves.Single();
        Assert.Equal((ResumeKind.Playthrough, "a", ResumeUnit.Seconds, 900m), (kind, id, request.Unit, request.Value));
        Assert.Equal(at.ToUnixTimeMilliseconds(), request.At.ToUnixTimeMilliseconds());
    }

    [Fact]
    public void The_players_position_is_kept_in_cora_with_this_devices_label()
    {
        var page = Open();
        page.Find(".trove-player-poster").Click();

        page.InvokeAsync(() => page.Instance.OnPosition(1_234));

        var (kind, id, request) = resume.Saves.Single();
        Assert.Equal((ResumeKind.Playthrough, "a"), (kind, id));
        Assert.Equal((ResumeUnit.Seconds, 1_234m, "browser"), (request.Unit, request.Value, request.Device));
        Assert.True(DateTimeOffset.UtcNow - request.At < TimeSpan.FromMinutes(1));
    }

    [Fact]
    public void A_save_that_fails_is_shrugged_off_for_the_next_open_to_send()
    {
        resume.SaveFailure = "CORA didn't answer.";
        var page = Open();
        page.Find(".trove-player-poster").Click();

        page.InvokeAsync(() => page.Instance.OnPosition(1_234));

        Assert.Single(resume.Saves);
        Assert.Empty(page.FindAll("[role=alert]"));
    }

    [Fact]
    public void A_spot_this_browser_sent_to_cora_is_marked_once_cora_has_it()
    {
        var page = Open();
        page.Find(".trove-player-poster").Click();

        page.InvokeAsync(() => page.Instance.OnPosition(1_234));

        var mark = module.Invocations.Single(i => i.Identifier == "markSaved");
        Assert.Equal(["a", 1_234], mark.Arguments);
    }

    [Fact]
    public void A_spot_cora_dropped_after_taking_it_is_not_offered_or_sent_back()
    {
        module.Setup<BrowserSpot?>("localPoint", _ => true).SetResult(new BrowserSpot(2_400, DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeMilliseconds(), Saved: true));
        var page = Open();

        page.WaitForAssertion(() => Assert.Contains(module.Invocations, i => i.Identifier == "localPoint"));
        Assert.StartsWith("Play", page.Find(".trove-player-hint").TextContent.Trim(), StringComparison.Ordinal);
        Assert.Empty(resume.Saves);
    }

    [Fact]
    public void A_finished_video_offers_this_browsers_rewatch_spot_and_keeps_it_out_of_cora()
    {
        library.Start("a", WatchState.Done, 4m, DateOnly.FromDateTime(DateTime.Today));
        module.Setup<BrowserSpot?>("localPoint", _ => true).SetResult(new BrowserSpot(4_200, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
        var page = Open();

        page.WaitForAssertion(() => Assert.Equal("Pick up at 1:10:00", page.Find(".trove-player-hint").TextContent.Trim()));
        Assert.Empty(resume.Saves);
    }

    [Fact]
    public void Reaching_the_end_forgets_the_spot_in_cora_too()
    {
        resume.Put(new ResumePoint(ResumeKind.Playthrough, "a", ResumeUnit.Seconds, 3_730, DateTimeOffset.UtcNow, "phone"));
        var page = Open();
        page.Find(".trove-player-poster").Click();

        page.InvokeAsync(() => page.Instance.OnEnded());

        Assert.Equal((ResumeKind.Playthrough, "a"), resume.Deletes.Single());
        Assert.Null(resume.Find(ResumeKind.Playthrough, "a"));
    }

    [Fact]
    public void The_end_waits_for_a_save_on_its_way_so_the_spot_stays_gone()
    {
        var page = Open();
        page.Find(".trove-player-poster").Click();
        resume.SaveGate = new TaskCompletionSource();

        // A report is still on its way to CORA when the video reaches its end.
        _ = page.InvokeAsync(() => page.Instance.OnPosition(1_234));
        _ = page.InvokeAsync(() => page.Instance.OnEnded());
        Assert.Empty(resume.Deletes);

        page.InvokeAsync(() => resume.SaveGate.SetResult());

        page.WaitForAssertion(() => Assert.Single(resume.Deletes));
        Assert.Null(resume.Find(ResumeKind.Playthrough, "a"));
    }

    [Fact]
    public void A_report_after_the_end_saves_nothing()
    {
        var page = Open();
        page.Find(".trove-player-poster").Click();

        page.InvokeAsync(() => page.Instance.OnEnded());
        page.InvokeAsync(() => page.Instance.OnPosition(1_234));

        Assert.Empty(resume.Saves);
    }
}
