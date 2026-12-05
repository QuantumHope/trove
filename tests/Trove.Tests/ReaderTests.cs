using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Trove.Core.Articles;
using Trove.Core.Resume;
using Trove.Core.Viewing;
using Trove.UI.Pages;
using Trove.UI.Viewing;

namespace Trove.Tests;

public sealed class ReaderTests : BunitContext
{
    private readonly ArticleBoardTests.FakeLibrary library = new();
    private readonly FakeFrames frames = new();
    private readonly FakeResumeStore spots;

    public ReaderTests()
    {
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<IArticleLibrary>(library);
        Services.AddSingleton<IFrameChecker>(frames);
        spots = Services.AddFakeResume();
    }

    private IRenderedComponent<Read> Open(string id) => Render<Read>(p => p.Add(r => r.Id, id));

    [Fact]
    public void A_page_that_allows_frames_shows_sandboxed_with_no_referrer_and_a_new_tab_link()
    {
        var page = Open("saved");

        var frame = page.Find(".trove-reader-frame iframe");
        Assert.Equal("https://example.com/saved", frame.GetAttribute("src"));
        Assert.Equal("no-referrer", frame.GetAttribute("referrerpolicy"));
        var sandbox = frame.GetAttribute("sandbox")!;
        Assert.Contains("allow-scripts", sandbox, StringComparison.Ordinal);
        Assert.DoesNotContain("allow-top-navigation", sandbox, StringComparison.Ordinal);
        Assert.Equal("https://example.com/saved", page.Find(".trove-reader-newtab").GetAttribute("href"));
        Assert.Equal("_blank", page.Find(".trove-reader-newtab").GetAttribute("target"));
        Assert.Equal(["https://example.com/saved"], frames.Checked);
    }

    [Fact]
    public void Opening_moves_it_to_reading_and_undo_puts_it_back()
    {
        var page = Open("saved");

        Assert.Equal(("saved", ReadState.Reading), (library.Moves[0].Id, library.Moves[0].Request.State));
        Assert.Contains("Moved to In progress", page.Find(".trove-viewer-moved").TextContent, StringComparison.Ordinal);

        page.Find(".trove-viewer-moved button").Click();

        Assert.Equal(ReadState.ReadNext, library.Moves[1].Request.State);
        Assert.Empty(page.FindAll(".trove-viewer-moved"));
    }

    [Fact]
    public void Try_again_after_a_failed_load_opens_the_article_fully()
    {
        library.LoadFailure = "CORA is restarting.";
        var page = Open("saved");
        Assert.Contains("didn't load", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);

        library.LoadFailure = null;
        page.Find("[role=alert] button").Click();

        Assert.Equal("https://example.com/saved", page.Find(".trove-reader-frame iframe").GetAttribute("src"));
        Assert.Equal(ReadState.Reading, library.Moves.Single().Request.State);
    }

    [Fact]
    public void An_article_already_being_read_isnt_moved_and_can_be_marked_read()
    {
        library.Extra = ArticleBoardTests.Saved("reading", "https://example.com/r", "Halfway", ReadState.Reading);
        var page = Open("reading");

        Assert.Empty(library.Moves);
        var forward = page.Find(".trove-reader-forward");
        forward.Click();
        Assert.Equal(ReadState.Done, library.Moves.Single().Request.State);
    }

    [Fact]
    public void A_site_that_refuses_frames_says_why_and_offers_a_new_tab_and_coras_copy()
    {
        frames.Answer = Framing.Blocked;
        library.Knowledge["saved"] = new CoraKnowledge(KnowledgeState.InCora, "doc1");
        var page = Open("saved");

        Assert.Empty(page.FindAll("iframe"));
        var panel = page.Find(".trove-reader-blocked");
        Assert.Contains("doesn't let other apps", panel.TextContent, StringComparison.Ordinal);
        Assert.Contains(panel.QuerySelectorAll("a"), a => a.GetAttribute("href") == "https://example.com/saved" && a.GetAttribute("target") == "_blank");
        Assert.Contains(panel.QuerySelectorAll("a"), a => a.GetAttribute("href") == "/knowledge/library/doc1" && a.TextContent.Contains("CORA's copy", StringComparison.Ordinal));
    }

    [Fact]
    public void When_cora_cant_tell_the_frame_is_tried_with_a_warning()
    {
        frames.Answer = Framing.Unknown;
        var page = Open("saved");

        Assert.NotNull(page.Find("iframe"));
        Assert.Contains("may stay blank", page.Find(".trove-reader-help").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void A_page_on_trove_s_own_address_is_never_framed_or_checked()
    {
        library.Extra = ArticleBoardTests.Saved("own", "http://localhost/admin/feeds", "CORA's feeds", ReadState.ReadNext);
        var page = Open("own");

        Assert.Empty(page.FindAll("iframe"));
        Assert.Empty(frames.Checked);
        Assert.Contains("part of CORA", page.Find(".trove-reader-blocked").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Where_you_stopped_on_another_device_sets_the_slider_and_says_where_it_came_from()
    {
        spots.Put(new ResumePoint(ResumeKind.Article, "saved", ResumeUnit.Percent, 45, DateTimeOffset.UtcNow.AddHours(-2), "phone"));

        var page = Open("saved");

        Assert.Equal("45", page.Find("#spot-range").GetAttribute("value"));
        Assert.Equal("Last saved 45% · from your phone", page.Find(".trove-spot-status").TextContent);
    }

    [Fact]
    public void Opening_doesnt_wait_on_the_spot()
    {
        spots.ListGate = new TaskCompletionSource();
        spots.Put(new ResumePoint(ResumeKind.Article, "saved", ResumeUnit.Percent, 45, DateTimeOffset.UtcNow.AddHours(-2), "phone"));

        var page = Open("saved");

        // The frame check and the move to In progress happen while the spot is still on its way.
        Assert.Equal(["https://example.com/saved"], frames.Checked);
        Assert.Equal(ReadState.Reading, library.Moves.Single().Request.State);

        page.InvokeAsync(() => spots.ListGate.SetResult());
        page.WaitForAssertion(() => Assert.Equal("Last saved 45% · from your phone", page.Find(".trove-spot-status").TextContent));
        Assert.Equal(0, spots.SingleReads);
    }

    [Fact]
    public void Save_spot_keeps_the_percent_in_cora_with_this_devices_label()
    {
        var page = Open("saved");

        page.Find("#spot-range").Input("60");
        Assert.Equal("60%", page.Find(".trove-spot-value").TextContent);
        page.Find("form.trove-spot-control").Submit();

        var save = spots.Saves.Single();
        Assert.Equal((ResumeKind.Article, "saved", ResumeUnit.Percent, 60m, "browser"),
            (save.Kind, save.ItemId, save.Request.Unit, save.Request.Value, save.Request.Device));
        Assert.Equal("Saved 60%", page.Find(".trove-spot-status").TextContent);
    }

    [Fact]
    public void A_newer_spot_saved_elsewhere_stands_and_the_slider_moves_to_it()
    {
        var page = Open("saved");
        spots.Put(new ResumePoint(ResumeKind.Article, "saved", ResumeUnit.Percent, 80, DateTimeOffset.UtcNow.AddHours(1), "desktop window"));

        page.Find("#spot-range").Input("20");
        page.Find("form.trove-spot-control").Submit();

        Assert.Equal("80", page.Find("#spot-range").GetAttribute("value"));
        Assert.Equal("A newer spot was already saved: 80% · from the desktop window", page.Find(".trove-spot-status").TextContent);
    }

    [Fact]
    public void A_spot_that_didnt_save_says_why()
    {
        spots.SaveFailure = "CORA is restarting.";
        var page = Open("saved");

        page.Find("form.trove-spot-control").Submit();

        Assert.Equal("That spot didn't save. CORA is restarting.", page.Find(".trove-spot-status").TextContent);
    }

    [Fact]
    public void A_finished_article_has_no_stopped_at_control()
    {
        library.Extra = ArticleBoardTests.Saved("finished", "https://example.com/f", "All read", ReadState.Done);

        var page = Open("finished");

        Assert.Empty(page.FindAll(".trove-spot-control"));
    }

    [Fact]
    public void An_unknown_article_says_so()
    {
        var page = Open("nope");

        Assert.Contains("isn't on your list", page.Find("h1").TextContent, StringComparison.Ordinal);
        Assert.Empty(library.Moves);
    }

    private sealed class FakeFrames : IFrameChecker
    {
        public Framing Answer { get; set; } = Framing.Allowed;

        public List<string> Checked { get; } = [];

        public Task<FrameCheck> CheckAsync(string url, CancellationToken cancellationToken = default)
        {
            Checked.Add(url);
            return Task.FromResult(new FrameCheck(url, Answer, Answer == Framing.Blocked ? "example.com doesn't let other apps show its pages in a frame." : null));
        }
    }

    [Fact]
    public void A_save_whose_answer_cant_be_read_says_it_may_have_saved()
    {
        spots.SaveError = new System.Text.Json.JsonException("Unexpected shape.");
        var page = Open("saved");

        page.Find("#spot-range").Input("60");
        page.Find("form.trove-spot-control").Submit();

        Assert.Equal("That spot may have saved, but CORA's answer couldn't be read. Reloading the page may fix it.",
            page.Find(".trove-spot-status").TextContent);
    }

    [Fact]
    public void A_spot_that_arrives_after_a_save_doesnt_move_the_slider_back()
    {
        spots.ListGate = new TaskCompletionSource();
        spots.Put(new ResumePoint(ResumeKind.Article, "saved", ResumeUnit.Percent, 45, DateTimeOffset.UtcNow.AddHours(-2), "phone"));
        var page = Open("saved");

        // The reader is open while the spot is still on its way.
        Assert.NotEmpty(page.FindAll("form.trove-spot-control"));
        page.Find("#spot-range").Input("70");
        page.Find("form.trove-spot-control").Submit();
        page.InvokeAsync(() => spots.ListGate.SetResult());

        page.WaitForAssertion(() => Assert.Equal("Saved 70%", page.Find(".trove-spot-status").TextContent));
        Assert.Equal("70", page.Find("#spot-range").GetAttribute("value"));
    }
}

public sealed class ReaderRulesTests
{
    private static readonly Uri App = new("https://cora.tail.ts.net/trove/");

    [Theory]
    [InlineData("https://example.com/a", null)]
    [InlineData("http://example.com/a", "isn't served over https")]
    [InlineData("https://cora.tail.ts.net/knowledge/library/1", "part of CORA")]
    [InlineData("https://CORA.tail.ts.net:443/knowledge/library/1", "part of CORA")]
    [InlineData("https://someone@cora.tail.ts.net/admin", "carries a sign-in")]
    [InlineData("https://cora.tail.ts.net:8443/other-app", null)]
    [InlineData("ftp://example.com/a", "isn't a web page")]
    [InlineData("not a link", "isn't a web page")]
    public void Trove_frames_only_https_pages_on_other_sites(string url, string? reason)
    {
        var said = ReaderRules.WontFrame(url, App);
        if (reason is null)
        {
            Assert.Null(said);
        }
        else
        {
            Assert.Contains(reason, said, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(ReadState.New, ReadState.Reading)]
    [InlineData(ReadState.ReadNext, ReadState.Reading)]
    [InlineData(ReadState.Reading, null)]
    [InlineData(ReadState.Done, null)]
    [InlineData(ReadState.Ignored, null)]
    public void Opening_an_article_moves_it_only_from_the_queue(ReadState from, ReadState? to) =>
        Assert.Equal(to, ReaderRules.OnOpen(from));

    [Theory]
    [InlineData(Core.Playthroughs.WatchState.New, Core.Playthroughs.WatchState.InProgress)]
    [InlineData(Core.Playthroughs.WatchState.WatchNext, Core.Playthroughs.WatchState.InProgress)]
    [InlineData(Core.Playthroughs.WatchState.InProgress, null)]
    [InlineData(Core.Playthroughs.WatchState.Done, null)]
    public void Playing_a_video_moves_it_only_from_the_queue(Core.Playthroughs.WatchState from, Core.Playthroughs.WatchState? to) =>
        Assert.Equal(to, ReaderRules.OnPlay(from));
}

public sealed class HttpFrameCheckerTests
{
    [Fact]
    public async Task Coras_answer_is_read_from_its_own_root_route()
    {
        var handler = new Handler(HttpStatusCode.OK, """{"url":"https://example.com/a","framing":"blocked","reason":"No frames."}""");
        var checker = new HttpFrameChecker(new HttpClient(handler) { BaseAddress = new Uri("https://cora.example/trove/") });

        var check = await checker.CheckAsync("https://example.com/a?b=1&c=2");

        Assert.Equal(new FrameCheck("https://example.com/a", Framing.Blocked, "No frames."), check);
        Assert.Equal("https://cora.example/web/frame-check?url=https%3A%2F%2Fexample.com%2Fa%3Fb%3D1%26c%3D2", handler.Asked!.ToString());
    }

    [Fact]
    public async Task A_refusal_or_an_outage_is_unknown_not_an_error()
    {
        var refused = new HttpFrameChecker(new HttpClient(new Handler(HttpStatusCode.BadRequest, """{"detail":"That address is on a private network."}""")) { BaseAddress = new Uri("https://cora.example/trove/") });
        var down = new HttpFrameChecker(new HttpClient(new Handler(null, "")) { BaseAddress = new Uri("https://cora.example/trove/") });

        var a = await refused.CheckAsync("https://10.0.0.1/");
        var b = await down.CheckAsync("https://example.com/");

        Assert.Equal(Framing.Unknown, a.Framing);
        Assert.Contains("private network", a.Reason, StringComparison.Ordinal);
        Assert.Equal(Framing.Unknown, b.Framing);
    }

    [Fact]
    public async Task An_answer_without_a_verdict_is_unknown()
    {
        var checker = new HttpFrameChecker(new HttpClient(new Handler(HttpStatusCode.OK, """{"url":"https://example.com/a"}""")) { BaseAddress = new Uri("https://cora.example/trove/") });

        Assert.Equal(Framing.Unknown, (await checker.CheckAsync("https://example.com/a")).Framing);
    }

    [Fact]
    public async Task A_check_that_takes_too_long_is_unknown()
    {
        var checker = new HttpFrameChecker(new HttpClient(new Hanging()) { BaseAddress = new Uri("https://cora.example/trove/"), Timeout = TimeSpan.FromMilliseconds(50) });

        var check = await checker.CheckAsync("https://example.com/a");

        Assert.Equal(Framing.Unknown, check.Framing);
    }

    private sealed class Hanging : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("unreachable");
        }
    }

    private sealed class Handler(HttpStatusCode? status, string body) : HttpMessageHandler
    {
        public Uri? Asked { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked = request.RequestUri;
            return status is { } code
                ? Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") })
                : throw new HttpRequestException("CORA is down.");
        }
    }
}
