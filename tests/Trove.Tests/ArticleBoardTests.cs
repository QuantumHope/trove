using Microsoft.Extensions.DependencyInjection;
using Trove.Core.Articles;
using Trove.Core.Resume;
using Trove.UI.Pages;

namespace Trove.Tests;

public sealed class ArticleBoardTests : BunitContext
{
    private static readonly DateTimeOffset Added = DateTimeOffset.Parse("2026-11-20T12:00:00Z");

    private readonly FakeLibrary library = new();
    private readonly FakeResumeStore spots;

    public ArticleBoardTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<IArticleLibrary>(library);
        spots = Services.AddFakeResume();
    }

    [Fact]
    public void An_article_in_progress_shows_how_far_you_got()
    {
        library.Extra = Saved("reading", "https://example.com/r", "Halfway", ReadState.Reading);
        spots.Put(new ResumePoint(ResumeKind.Article, "reading", ResumeUnit.Percent, 45, Added, "phone"));
        spots.Put(new ResumePoint(ResumeKind.Article, "saved", ResumeUnit.Percent, 10, Added, "phone"));

        var page = Render<Articles>();

        Assert.Equal("45% read", page.Find("[data-article=reading] .trove-spot").TextContent);
        Assert.Empty(page.FindAll("[data-article=saved] .trove-spot"));
    }

    [Fact]
    public void Finishing_an_article_drops_its_spot_and_undo_brings_it_back()
    {
        library.Extra = Saved("reading", "https://example.com/r", "Halfway", ReadState.Reading);
        var spot = new ResumePoint(ResumeKind.Article, "reading", ResumeUnit.Percent, 45, Added, "phone");
        spots.Put(spot);
        var page = Render<Articles>();

        Menu(page, "reading");
        page.Find("[data-article=reading] .trove-article-forward").Click();
        Assert.Empty(page.FindAll("[data-article=reading] .trove-spot"));

        page.FindAll(".trove-undo button").Single(b => b.TextContent == "Undo").Click();

        var save = spots.Saves.Single();
        Assert.Equal((45m, Added, "phone"), (save.Request.Value, save.Request.At, save.Request.Device));
        Assert.Equal("45% read", page.Find("[data-article=reading] .trove-spot").TextContent);
    }

    [Fact]
    public void Undo_after_remove_brings_the_spot_back_on_the_saved_again_article()
    {
        library.Extra = Saved("reading", "https://example.com/r", "Halfway", ReadState.Reading);
        spots.Put(new ResumePoint(ResumeKind.Article, "reading", ResumeUnit.Percent, 45, Added, "phone"));
        var page = Render<Articles>();

        Menu(page, "reading");
        page.Find("[data-article=reading] .trove-article-remove").Click();
        page.FindAll(".trove-undo button").Single(b => b.TextContent == "Undo").Click();

        // Saved again under a new id, with the spot's own time and device.
        var save = spots.Saves.Single();
        Assert.Equal((ResumeKind.Article, "new", 45m, Added, "phone"), (save.Kind, save.ItemId, save.Request.Value, save.Request.At, save.Request.Device));
        Assert.Equal("45% read", page.Find("[data-article=new] .trove-spot").TextContent);
    }

    [Fact]
    public void A_pasted_link_is_saved_and_shows_in_up_next()
    {
        var page = Render<Articles>();
        page.Find(".trove-add-open").Click();

        page.Find("#article-url").Input("https://example.com/new");
        page.Find("#article-title").Input("  A new one  ");
        page.Find("form").Submit();

        Assert.Equal(new AddArticleRequest("https://example.com/new", "A new one", AddToCora: false), library.Adds.Single());
        Assert.Contains("Added to Up next", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
        Assert.Contains("A new one", page.Find("[aria-label='Up next']").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("#article-url"));
        page.Find(".trove-add-open").Click();
        Assert.Equal("", page.Find("#article-url").GetAttribute("value"));
    }

    [Fact]
    public void A_link_already_on_the_list_says_so_and_is_not_shown_twice()
    {
        var page = Render<Articles>();
        page.Find(".trove-add-open").Click();

        page.Find("#article-url").Input("https://example.com/saved");
        page.Find("form").Submit();

        Assert.Contains("already on your list", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
        Assert.Single(page.FindAll("[data-article=saved]"));
    }

    [Fact]
    public void A_refused_link_shows_the_modules_reason()
    {
        library.AddFailure = "That isn't a web address. Links start with https:// or http://.";
        var page = Render<Articles>();
        page.Find(".trove-add-open").Click();

        page.Find("#article-url").Input("not a link");
        page.Find("form").Submit();

        Assert.Contains("Links start with https://", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Moving_to_done_sends_the_persons_date_and_shows_when_it_was_read()
    {
        var page = Render<Articles>();

        Menu(page, "saved");
        page.Find($"[data-article=saved] [data-move={ReadState.Done}]").Click();

        var (id, request) = library.Moves.Single();
        Assert.Equal("saved", id);
        Assert.Equal(ReadState.Done, request.State);
        Assert.NotNull(request.Today);
        Assert.Contains("Read ", page.Find("[aria-label=Done] [data-article=saved]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_saved_links_offer_remove()
    {
        var page = Render<Articles>();

        Menu(page, "feed");
        Assert.Empty(page.FindAll("[data-article=feed] .trove-article-remove"));
        Menu(page, "feed");

        Menu(page, "saved");
        page.Find("[data-article=saved] .trove-article-remove").Click();

        Assert.Equal("saved", library.Removes.Single());
        Assert.Empty(page.FindAll("[data-article=saved]"));
    }

    [Fact]
    public void Undo_after_remove_saves_the_link_again_in_its_old_column()
    {
        var page = Render<Articles>();

        Menu(page, "saved");
        page.Find("[data-article=saved] .trove-article-remove").Click();
        Assert.Contains("Removed Saved earlier", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
        page.FindAll(".trove-undo button").Single(b => b.TextContent == "Undo").Click();

        Assert.Equal(new AddArticleRequest("https://example.com/saved", "Saved earlier", AddToCora: false), library.Adds.Single());
        Assert.Contains("Saved earlier", page.Find("[aria-label='Up next']").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Undo_after_a_move_puts_it_back()
    {
        var page = Render<Articles>();

        Menu(page, "feed");
        page.Find("[data-article=feed] .trove-article-forward").Click();
        Assert.Contains("Moved From a feed to Up next", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
        page.FindAll(".trove-undo button").Single(b => b.TextContent == "Undo").Click();

        Assert.Equal(("feed", ReadState.New), (library.Moves.Last().Id, library.Moves.Last().Request.State));
        Assert.Contains("From a feed", page.Find("[aria-label=Backlog]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void The_add_form_stays_closed_until_asked_unless_the_list_is_empty()
    {
        var page = Render<Articles>();
        Assert.Empty(page.FindAll("#article-url"));
        Assert.Equal("false", page.Find(".trove-add-open").GetAttribute("aria-expanded"));

        library.Clear();
        page = Render<Articles>();
        Assert.NotNull(page.Find("#article-url"));
    }

    [Fact]
    public void Undo_back_to_done_keeps_the_day_it_was_read()
    {
        var read = new DateOnly(2026, 11, 1);
        library.Put(Saved("old", "https://example.com/old", "Read a while ago", ReadState.Done) with { ReadOn = read });
        var page = Render<Articles>();

        Menu(page, "old");
        page.Find($"[data-article=old] [data-move={ReadState.Reading}]").Click();
        page.FindAll(".trove-undo button").Single(b => b.TextContent == "Undo").Click();

        Assert.Equal((ReadState.Done, read), (library.Moves.Last().Request.State, library.Moves.Last().Request.Today));
    }

    [Fact]
    public void A_page_CORA_couldnt_read_waits_in_a_banner()
    {
        library.Knowledge["saved"] = new CoraKnowledge(KnowledgeState.NotInCora);
        library.CoraAnswer = new CoraKnowledge(KnowledgeState.Failed, "c3", "failed");
        var page = Render<Articles>();

        Menu(page, "saved");
        page.Find("[data-article=saved] .trove-cora-add-menu").Click();

        Assert.Contains("CORA couldn't read this page.", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll(".trove-undo"));
    }

    [Fact]
    public void A_failed_send_links_to_where_CORA_says_why()
    {
        library.Knowledge["saved"] = new CoraKnowledge(KnowledgeState.Failed, "c3", "failed");
        var page = Render<Articles>();

        Menu(page, "saved");

        Assert.Equal("/admin/changesets/c3", page.Find("[data-article=saved] .trove-cora-open-menu").GetAttribute("href"));
    }

    [Fact]
    public void An_undo_the_module_refuses_says_why_in_a_banner()
    {
        var page = Render<Articles>();

        Menu(page, "saved");
        page.Find("[data-article=saved] .trove-article-remove").Click();
        library.AddFailure = "That isn't a web address.";
        page.FindAll(".trove-undo button").Single(b => b.TextContent == "Undo").Click();

        Assert.Contains("That isn't a web address.", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Add_names_the_form_it_opens_only_while_it_is_there()
    {
        var page = Render<Articles>();
        Assert.Null(page.Find(".trove-add-open").GetAttribute("aria-controls"));

        page.Find(".trove-add-open").Click();
        Assert.Equal("add-article", page.Find(".trove-add-open").GetAttribute("aria-controls"));
    }

    private static void Menu(IRenderedComponent<Articles> page, string id) => page.Find($"[data-article={id}] .trove-menu-button").Click();

    [Fact]
    public void A_feed_article_names_its_feed_opens_in_the_reader_and_has_a_new_tab_link()
    {
        var page = Render<Articles>();

        var card = page.Find("[data-article=feed]");
        Assert.Contains("Example feed", card.TextContent, StringComparison.Ordinal);
        var link = page.Find("[data-article=feed] .trove-article-title");
        Assert.Equal("library/articles/read/feed", link.GetAttribute("href"));
        Assert.Null(link.GetAttribute("target"));
        Menu(page, "feed");
        var external = page.Find("[data-article=feed] .trove-external");
        Assert.Equal("https://feed.example.com/post", external.GetAttribute("href"));
        Assert.Equal("_blank", external.GetAttribute("target"));
        Assert.Contains("noopener", external.GetAttribute("rel"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_list_that_fails_to_load_says_why_and_tries_again()
    {
        library.LoadFailure = "The Trove module is not in use.";
        var page = Render<Articles>();

        Assert.Contains("not in use", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);

        library.LoadFailure = null;
        page.FindAll("button").Single(b => b.TextContent == "Try again").Click();

        Assert.NotNull(page.Find("[data-article=saved]"));
    }

    [Fact]
    public void Feed_posts_that_did_not_come_through_say_why_and_where_feeds_are_kept()
    {
        library.Feeds = new FeedSyncStatus(Connected: true, LastSyncedAt: Added, Error: "CORA couldn't be reached for new feed posts.");
        var page = Render<Articles>();

        var banner = page.Find("[role=alert]");
        Assert.Contains("couldn't be reached", banner.TextContent, StringComparison.Ordinal);
        Assert.Equal("/admin/feeds", banner.QuerySelector("a")!.GetAttribute("href"));
        Assert.NotNull(page.Find("[data-article=saved]"));
    }

    [Fact]
    public void When_cora_is_away_for_both_feeds_and_knowledge_one_note_says_so()
    {
        library.Feeds = new FeedSyncStatus(Connected: true, LastSyncedAt: Added, Error: "CORA couldn't be reached for new feed posts.");
        library.KnowledgeError = "CORA couldn't be reached to say which articles it has read.";
        var page = Render<Articles>();

        Assert.Single(page.FindAll(".trove-banner"));
        Assert.Contains("CORA couldn't be reached just now", page.Find(".trove-cora-away").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void A_healthy_feed_copy_shows_no_banner_and_links_to_feeds_in_cora()
    {
        library.Feeds = new FeedSyncStatus(Connected: true, LastSyncedAt: Added, Error: null);
        var page = Render<Articles>();

        Assert.Empty(page.FindAll("[role=alert]"));
        Assert.Contains(page.FindAll("a"), a => a.GetAttribute("href") == "/admin/feeds" && a.TextContent.Contains("Feeds in CORA", StringComparison.Ordinal));
    }

    [Fact]
    public void A_feed_named_for_its_author_names_them_once()
    {
        library.Extra = Saved("blog", "https://jvns.ca/blog/dns", "DNS", ReadState.New, ArticleSource.Feed, "Julia Evans") with { Author = "Julia Evans" };
        var page = Render<Articles>();

        var meta = page.Find("[data-article=blog]").TextContent;
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(meta, "Julia Evans"));
    }

    [Fact]
    public void Each_card_says_whether_CORA_has_read_it()
    {
        library.Knowledge["saved"] = new CoraKnowledge(KnowledgeState.InCora, "c1", "applied");
        library.Knowledge["feed"] = new CoraKnowledge(KnowledgeState.Queued, "c2", "open");
        var page = Render<Articles>();

        var saved = page.Find("[data-article=saved] .trove-article-cora");
        Assert.Contains("In CORA", saved.TextContent, StringComparison.Ordinal);
        Assert.Null(saved.QuerySelector("a"));
        Assert.Null(saved.QuerySelector("button"));
        Menu(page, "saved");
        var view = page.Find("[data-article=saved] .trove-cora-open-menu");
        Assert.Equal("View in CORA", view.TextContent.Trim());
        Assert.Equal("/knowledge/library/c1", view.GetAttribute("href"));

        var feed = page.Find("[data-article=feed] .trove-article-cora");
        Assert.Contains("Ready to review", feed.TextContent, StringComparison.Ordinal);
        var review = feed.QuerySelector("a")!;
        Assert.Equal("Review in CORA", review.TextContent.Trim());
        Assert.Equal("/admin/changesets/c2", review.GetAttribute("href"));
    }

    [Fact]
    public void An_article_CORA_hasnt_read_can_be_added_from_its_card()
    {
        library.Knowledge["saved"] = new CoraKnowledge(KnowledgeState.NotInCora);
        var page = Render<Articles>();

        Assert.Null(page.Find("[data-article=saved] .trove-article-cora").QuerySelector("button"));
        Menu(page, "saved");
        page.Find("[data-article=saved] .trove-cora-add-menu").Click();

        Assert.Equal(["saved"], library.CoraAdds);
        var cora = page.Find("[data-article=saved] .trove-article-cora");
        Assert.Contains("Needs your check", cora.TextContent, StringComparison.Ordinal);
        Assert.Equal("/admin/changesets/c9/document", cora.QuerySelector("a")!.GetAttribute("href"));
        Assert.Null(cora.QuerySelector("button"));
        var status = page.Find(".trove-undo");
        Assert.Contains("Check its text there, then press Analyze", status.TextContent, StringComparison.Ordinal);
        Assert.Equal("/admin/changesets/c9/document", status.QuerySelector("a")!.GetAttribute("href"));
    }

    [Fact]
    public void A_page_CORA_is_still_reading_or_bringing_in_offers_only_what_fits()
    {
        library.Knowledge["saved"] = new CoraKnowledge(KnowledgeState.Queued, "c4", "drafting");
        library.Knowledge["feed"] = new CoraKnowledge(KnowledgeState.Queued);
        var page = Render<Articles>();

        var saved = page.Find("[data-article=saved] .trove-article-cora");
        Assert.Contains("CORA is reading", saved.TextContent, StringComparison.Ordinal);
        Assert.Null(saved.QuerySelector("a"));
        Menu(page, "saved");
        Assert.Equal("/admin/changesets/c4", page.Find("[data-article=saved] .trove-cora-open-menu").GetAttribute("href"));

        var feed = page.Find("[data-article=feed] .trove-article-cora");
        Assert.Contains("On its way to CORA", feed.TextContent, StringComparison.Ordinal);
        Assert.Null(feed.QuerySelector("a"));
        Assert.Null(feed.QuerySelector("button"));
    }

    [Fact]
    public void Each_row_leads_with_the_next_step_outside_its_menu()
    {
        var page = Render<Articles>();

        var start = page.Find("[data-article=saved] .trove-article-forward");
        Assert.Equal("Start reading", start.TextContent.Trim());
        Assert.Equal("library/articles/read/saved", start.GetAttribute("href"));
        Assert.Null(start.Closest(".trove-menu"));

        page.Find("[data-article=feed] .trove-article-forward").Click();
        Assert.Equal(("feed", ReadState.ReadNext), (library.Moves.Last().Id, library.Moves.Last().Request.State));
    }

    [Fact]
    public void A_new_feed_post_can_be_skipped_with_its_skip_button()
    {
        var page = Render<Articles>();

        page.Find("[data-article=feed] .trove-article-skip").Click();

        Assert.Equal(("feed", ReadState.Ignored), (library.Moves.Last().Id, library.Moves.Last().Request.State));
        Assert.Contains("Skipped From a feed", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void A_page_CORA_wont_read_says_why_and_offers_another_try()
    {
        library.Knowledge["saved"] = new CoraKnowledge(KnowledgeState.NotInCora);
        library.CoraFailure = new InvalidOperationException("CORA couldn't read this page. The site answered 403.");
        var page = Render<Articles>();

        Menu(page, "saved");
        page.Find("[data-article=saved] .trove-cora-add-menu").Click();

        Assert.Contains("The site answered 403.", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);
        Menu(page, "saved");
        Assert.Equal("Add to CORA", page.Find("[data-article=saved] .trove-cora-add-menu").TextContent.Trim());

        library.Knowledge["saved"] = new CoraKnowledge(KnowledgeState.Failed, "c3", "failed");
        page = Render<Articles>();
        Assert.Equal("Send to CORA again", page.Find("[data-article=saved] .trove-cora-add").TextContent.Trim());
    }

    [Fact]
    public void A_brand_new_link_can_go_to_CORA_as_it_is_saved()
    {
        var page = Render<Articles>();
        page.Find(".trove-add-open").Click();

        page.Find("#article-url").Input("https://example.com/not-anywhere-yet");
        page.Find(".trove-add-cora input").Change(true);
        page.Find("form").Submit();

        Assert.True(library.Adds.Single().AddToCora);
        var status = page.Find(".trove-undo").TextContent;
        Assert.Contains("Added to Up next. CORA has the page.", status, StringComparison.Ordinal);
    }

    [Fact]
    public void A_link_CORA_wont_take_is_still_saved_and_says_why()
    {
        library.AddCoraError = "CORA couldn't read this page. It isn't a web page.";
        var page = Render<Articles>();
        page.Find(".trove-add-open").Click();

        page.Find("#article-url").Input("https://example.com/file.zip");
        page.Find(".trove-add-cora input").Change(true);
        page.Find("form").Submit();

        Assert.Contains("Added to Up next. CORA couldn't read this page.", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);
        Assert.NotNull(page.Find("[data-article=new]"));
    }

    [Fact]
    public void When_CORA_cant_be_asked_the_list_still_shows_and_says_why()
    {
        library.KnowledgeError = "CORA couldn't be reached to say which articles it has read.";
        var page = Render<Articles>();

        Assert.Contains("Couldn't check which articles are in CORA.", page.Markup, StringComparison.Ordinal);
        Assert.Empty(page.FindAll(".trove-article-cora"));
        Assert.NotNull(page.Find("[data-article=saved]"));
    }

    internal static Article Saved(string id, string url, string title, ReadState state, ArticleSource source = ArticleSource.Link, string? sourceName = null) =>
        new(id, url, title, new Uri(url).Host, null, null, null, source, sourceName, Added, state, null);

    [Fact]
    public void A_list_in_a_shape_this_app_cant_read_says_so_and_tries_again()
    {
        library.LoadException = new System.Text.Json.JsonException("Unknown ReadState.");
        var page = Render<Articles>();

        Assert.Contains("couldn't read", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);

        library.LoadException = null;
        page.FindAll("button").Single(b => b.TextContent == "Try again").Click();

        Assert.NotNull(page.Find("[data-article=saved]"));
    }

    [Fact]
    public void A_card_moved_while_CORA_reads_it_stays_where_it_was_moved()
    {
        library.Knowledge["saved"] = new CoraKnowledge(KnowledgeState.NotInCora);
        library.CoraGate = new TaskCompletionSource();
        var page = Render<Articles>();

        Menu(page, "saved");
        page.Find("[data-article=saved] .trove-cora-add-menu").Click();
        Menu(page, "saved");
        page.Find($"[data-article=saved] [data-move={ReadState.New}]").Click();
        library.CoraGate.SetResult();

        page.WaitForAssertion(() =>
        {
            var card = page.Find("[data-article=saved]");
            Assert.Contains("From a feed", page.Find("[aria-label=Backlog]").TextContent, StringComparison.Ordinal);
            Assert.Contains("Saved earlier", page.Find("[aria-label=Backlog]").TextContent, StringComparison.Ordinal);
            Assert.Equal("Needs your check", card.QuerySelector(".trove-cora-badge")!.TextContent.Trim());
        });
    }

    internal sealed class FakeLibrary : IArticleLibrary
    {
        private readonly List<Article> articles =
        [
            Saved("saved", "https://example.com/saved", "Saved earlier", ReadState.ReadNext),
            Saved("feed", "https://feed.example.com/post", "From a feed", ReadState.New, ArticleSource.Feed, "Example feed"),
        ];

        public string? LoadFailure { get; set; }

        public Exception? LoadException { get; set; }

        /// <summary>When set, Add to CORA waits for this before answering, with the article as it stood when pressed.</summary>
        public TaskCompletionSource? CoraGate { get; set; }

        public FeedSyncStatus? Feeds { get; set; }

        public Article? Extra { get; set; }

        public string? AddFailure { get; set; }

        public List<AddArticleRequest> Adds { get; } = [];

        public List<(string Id, MoveArticleRequest Request)> Moves { get; } = [];

        public List<string> Removes { get; } = [];

        public Dictionary<string, CoraKnowledge> Knowledge { get; } = [];

        public string? KnowledgeError { get; set; }

        public List<string> CoraAdds { get; } = [];

        public Exception? CoraFailure { get; set; }

        public string? AddCoraError { get; set; }

        /// <summary>When set, what Add to CORA comes back with instead of a queued page.</summary>
        public CoraKnowledge? CoraAnswer { get; set; }

        public void Clear() => articles.Clear();

        public void Put(Article article) => articles.Add(article);

        private Article WithCora(Article a) => a with { Cora = Knowledge.GetValueOrDefault(a.Id) };

        public Task<ArticleBoard> GetBoardAsync(CancellationToken cancellationToken = default) =>
            LoadException is { } thrown
                ? Task.FromException<ArticleBoard>(thrown)
                : LoadFailure is { } failure
                ? Task.FromException<ArticleBoard>(new HttpRequestException(failure))
                : Task.FromResult(new ArticleBoard(
                    [.. articles.Select(WithCora), .. Extra is null ? Array.Empty<Article>() : [Extra]], Feeds, KnowledgeError));

        public Task<AddArticleResult> AddAsync(AddArticleRequest request, CancellationToken cancellationToken = default)
        {
            Adds.Add(request);
            if (AddFailure is { } failure)
            {
                throw new ArgumentException(failure);
            }

            if (articles.FirstOrDefault(a => a.Url == request.Url) is { } existing)
            {
                return Task.FromResult(new AddArticleResult(existing, AlreadySaved: true));
            }

            var article = Saved("new", request.Url, request.Title ?? request.Url, ReadState.ReadNext);
            articles.Add(article);
            if (request.AddToCora && AddCoraError is { } coraError)
            {
                return Task.FromResult(new AddArticleResult(article, AlreadySaved: false, coraError));
            }

            return Task.FromResult(new AddArticleResult(
                request.AddToCora ? article with { Cora = new CoraKnowledge(KnowledgeState.Queued, "c9", "pending") } : article,
                AlreadySaved: false));
        }

        public Task<Article> MoveAsync(string id, MoveArticleRequest request, CancellationToken cancellationToken = default)
        {
            Moves.Add((id, request));
            var moved = (Extra?.Id == id ? Extra : articles.Single(a => a.Id == id)) with
            {
                State = request.State,
                ReadOn = request.State == ReadState.Done ? request.Today : null,
            };
            if (Extra?.Id == id)
            {
                Extra = moved;
            }
            else
            {
                articles[articles.FindIndex(a => a.Id == id)] = moved;
            }

            return Task.FromResult(moved);
        }

        public Task<Article> AddToCoraAsync(string id, CancellationToken cancellationToken = default)
        {
            CoraAdds.Add(id);
            if (CoraFailure is { } failure)
            {
                return Task.FromException<Article>(failure);
            }

            Knowledge[id] = CoraAnswer ?? new CoraKnowledge(KnowledgeState.Queued, "c9", "unread");
            var asPressed = WithCora(articles.Single(a => a.Id == id));
            return CoraGate is { } gate ? AnswerLaterAsync(gate, asPressed) : Task.FromResult(asPressed);
        }

        private static async Task<Article> AnswerLaterAsync(TaskCompletionSource gate, Article answer)
        {
            await gate.Task;
            return answer;
        }

        public Task RemoveAsync(string id, CancellationToken cancellationToken = default)
        {
            Removes.Add(id);
            articles.RemoveAll(a => a.Id == id);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public void The_list_shows_before_the_spots_arrive()
    {
        library.Extra = Saved("reading", "https://example.com/r", "Halfway", ReadState.Reading);
        spots.ListGate = new TaskCompletionSource();
        spots.Put(new ResumePoint(ResumeKind.Article, "reading", ResumeUnit.Percent, 45, Added, "phone"));

        var page = Render<Articles>();

        Assert.NotEmpty(page.FindAll("[data-article=reading]"));
        Assert.Empty(page.FindAll("[data-article=reading] .trove-spot"));

        page.InvokeAsync(() => spots.ListGate.SetResult());
        page.WaitForAssertion(() => Assert.Equal("45% read", page.Find("[data-article=reading] .trove-spot").TextContent));
    }
}
