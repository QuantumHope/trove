using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Trove.Core.Books;
using Trove.Core.Resume;
using Trove.UI.Pages;

namespace Trove.Tests;

/// <summary>Today is Dec 3, 2026 in the person's own zone, for the moves and the goal's pace.</summary>
internal sealed class DecemberClock : TimeProvider
{
    public static readonly DateOnly Today = new(2026, 12, 3);

    public override DateTimeOffset GetUtcNow() => new(2026, 12, 3, 17, 0, 0, TimeSpan.Zero);

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}

/// <summary>A clock a test can move, to cross midnight between two presses.</summary>
internal sealed class MovableClock(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}

public sealed class BookBoardTests : BunitContext
{
    private static readonly DateTimeOffset Earlier = new(2026, 12, 2, 21, 0, 0, TimeSpan.Zero);

    private readonly FakeBookLibrary library = new();
    private readonly FakeResumeStore spots;

    public BookBoardTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<TimeProvider>(new DecemberClock());
        Services.AddSingleton<IBookLibrary>(library);
        spots = Services.AddFakeResume();
    }

    private void DuneHasPages(int pages)
    {
        var index = library.Books.FindIndex(b => b.Id == "dune");
        library.Books[index] = library.Books[index] with { Pages = pages };
    }

    private static void WhereYouAre(IRenderedComponent<Books> page, string id)
    {
        page.Find($"[data-book={id}] .trove-menu-button").Click();
        page.Find($"[data-book={id}] .trove-book-where").Click();
    }

    [Fact]
    public void A_book_in_progress_shows_where_you_are_and_a_finished_one_doesnt()
    {
        DuneHasPages(380);
        spots.Put(new ResumePoint(ResumeKind.Book, "dune", ResumeUnit.Page, 112, Earlier, "phone"));
        spots.Put(new ResumePoint(ResumeKind.Book, "hobbit", ResumeUnit.Percent, 90, Earlier, "phone"));

        var page = Render<Books>();

        Assert.Equal("Page 112 of 380", page.Find("[data-book=dune] .trove-spot").TextContent);
        Assert.Empty(page.FindAll("[data-book=hobbit] .trove-spot"));
    }

    [Fact]
    public void Where_you_are_is_offered_only_for_a_book_in_progress()
    {
        var page = Render<Books>();

        page.Find("[data-book=dune] .trove-menu-button").Click();
        Assert.NotNull(page.Find("[data-book=dune] .trove-book-where"));
        page.Find("[data-book=hobbit] .trove-menu-button").Click();
        Assert.Empty(page.FindAll("[data-book=hobbit] .trove-book-where"));
    }

    [Fact]
    public void A_page_is_kept_in_cora_shown_on_the_card_and_undo_takes_it_back()
    {
        DuneHasPages(380);
        var page = Render<Books>();
        WhereYouAre(page, "dune");

        Assert.Equal("of 380", page.Find(".trove-spot-dialog .trove-spot-of").TextContent);
        page.Find("#spot-value").Input("112");
        page.Find(".trove-spot-form").Submit();

        var save = spots.Saves.Single();
        Assert.Equal((ResumeKind.Book, "dune", ResumeUnit.Page, 112m, "browser"),
            (save.Kind, save.ItemId, save.Request.Unit, save.Request.Value, save.Request.Device));
        Assert.Empty(page.FindAll(".trove-spot-dialog"));
        Assert.Equal("Page 112 of 380", page.Find("[data-book=dune] .trove-spot").TextContent);
        Assert.Contains("Dune: Page 112 of 380", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);

        page.Find(".trove-undo button").Click();

        Assert.Equal((ResumeKind.Book, "dune"), spots.Deletes.Last());
        Assert.Empty(page.FindAll("[data-book=dune] .trove-spot"));
    }

    [Theory]
    [InlineData("Percent", "38", ResumeUnit.Percent, 38, "38%")]
    [InlineData("Seconds", "4:12", ResumeUnit.Seconds, 15_120, "4:12 in")]
    [InlineData("Page", "1,200", ResumeUnit.Page, 1_200, "Page 1,200")]
    public void A_percent_or_audiobook_time_is_kept_too(string tab, string typed, ResumeUnit unit, int value, string shown)
    {
        var page = Render<Books>();
        WhereYouAre(page, "dune");

        page.Find($".trove-spot-units [data-unit={tab}]").Click();
        page.Find("#spot-value").Input(typed);
        page.Find(".trove-spot-form").Submit();

        Assert.Equal((unit, (decimal)value), (spots.Saves.Single().Request.Unit, spots.Saves.Single().Request.Value));
        Assert.Equal(shown, page.Find("[data-book=dune] .trove-spot").TextContent);
    }

    [Theory]
    [InlineData("Seconds", "4.12", "Use hours and minutes, such as 4:12.")]
    [InlineData("Page", "0", "A page is between 1 and 100,000.")]
    [InlineData("Page", "12.5", "Type a whole page.")]
    [InlineData("Percent", "140", "A percent is between 0 and 100.")]
    [InlineData("Percent", "", "Type the percent.")]
    public void A_spot_that_cant_be_kept_says_why_and_saves_nothing(string tab, string typed, string problem)
    {
        var page = Render<Books>();
        WhereYouAre(page, "dune");

        page.Find($".trove-spot-units [data-unit={tab}]").Click();
        page.Find("#spot-value").Input(typed);
        page.Find(".trove-spot-form").Submit();

        Assert.Equal(problem, page.Find(".trove-spot-dialog [role=alert]").TextContent);
        Assert.Empty(spots.Saves);
    }

    [Fact]
    public void The_dialog_opens_on_the_spot_you_have_and_can_clear_it_with_an_undo()
    {
        var spot = new ResumePoint(ResumeKind.Book, "dune", ResumeUnit.Seconds, 15_120, Earlier, "phone");
        spots.Put(spot);
        var page = Render<Books>();
        WhereYouAre(page, "dune");

        Assert.Equal("true", page.Find(".trove-spot-units [data-unit=Seconds]").GetAttribute("aria-pressed"));
        Assert.Equal("false", page.Find(".trove-spot-units [data-unit=Page]").GetAttribute("aria-pressed"));
        Assert.Empty(page.FindAll(".trove-spot-units [role=radio]"));
        Assert.Equal("4:12", page.Find("#spot-value").GetAttribute("value"));
        page.Find(".trove-spot-clear").Click();

        Assert.Null(spots.Find(ResumeKind.Book, "dune"));
        Assert.Empty(page.FindAll("[data-book=dune] .trove-spot"));
        Assert.Contains("Cleared your spot in Dune", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);

        page.Find(".trove-undo button").Click();

        Assert.Equal(spot, spots.Find(ResumeKind.Book, "dune"));
        Assert.Equal("4:12 in", page.Find("[data-book=dune] .trove-spot").TextContent);
    }

    [Fact]
    public void A_newer_spot_from_another_device_stands_and_says_so()
    {
        spots.Put(new ResumePoint(ResumeKind.Book, "dune", ResumeUnit.Page, 200, new DateTimeOffset(2026, 12, 3, 18, 0, 0, TimeSpan.Zero), "phone"));
        var page = Render<Books>();
        WhereYouAre(page, "dune");

        page.Find("#spot-value").Input("150");
        page.Find(".trove-spot-form").Submit();

        Assert.Equal("Page 200", page.Find("[data-book=dune] .trove-spot").TextContent);
        Assert.Contains("A newer spot was already saved for Dune: Page 200 · from your phone", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Finishing_a_book_drops_its_spot_and_undo_brings_it_back()
    {
        var spot = new ResumePoint(ResumeKind.Book, "dune", ResumeUnit.Page, 112, Earlier, "phone");
        spots.Put(spot);
        var page = Render<Books>();

        page.Find("[data-book=dune] .trove-book-forward").Click();
        page.FindAll(".trove-dialog-actions button").Single(b => b.TextContent == "No rating").Click();
        Assert.Empty(page.FindAll("[data-book=dune] .trove-spot"));

        page.Find(".trove-undo button").Click();

        var save = spots.Saves.Single();
        Assert.Equal((112m, Earlier, "phone"), (save.Request.Value, save.Request.At, save.Request.Device));
        Assert.Equal("Page 112", page.Find("[data-book=dune] .trove-spot").TextContent);
    }

    [Fact]
    public void Each_book_shows_in_its_column_with_its_details()
    {
        var page = Render<Books>();

        Assert.Contains("Dune", page.Find("[aria-label='In progress']").TextContent, StringComparison.Ordinal);
        var hobbit = page.Find("[data-book=hobbit]");
        Assert.Contains("★ 4.5 · Read Mar 4, 2026", hobbit.TextContent, StringComparison.Ordinal);
        Assert.Contains("Audiobook", page.Find("[data-book=kings] .trove-book-formats").TextContent, StringComparison.Ordinal);
        Assert.Equal("https://covers.openlibrary.org/b/id/11481354-M.jpg", page.Find("[data-book=dune] img").GetAttribute("src"));
        Assert.Equal("H", page.Find("[data-book=hobbit] .trove-cover-initials").TextContent.Trim());
    }

    [Fact]
    public void A_search_result_is_added_to_up_next_and_one_already_saved_says_where_it_is()
    {
        library.SearchAnswer = new BookSearchResponse("piranesi", [
            new BookSearchResult("OL20044034W", "Piranesi", ["Susanna Clarke"], 2020, 10520443, 40, "9781635575637", 272, null),
            new BookSearchResult("OL893415W", "Dune", ["Frank Herbert"], 1965, 11481354, 300, null, 600, "dune"),
        ], null);
        var page = Render<Books>();
        page.Find(".trove-add-open").Click();

        page.Find("#book-query").Input("piranesi");
        page.Find("form[role=search]").Submit();

        Assert.Equal("piranesi", library.Searches.Single());
        Assert.Contains("In In progress", page.Find("[data-work=OL893415W]").TextContent, StringComparison.Ordinal);
        page.Find("[data-work=OL20044034W] .trove-book-add").Click();

        var added = library.Adds.Single();
        Assert.Equal("OL20044034W", added.WorkKey);
        Assert.Equal(BookState.ReadNext, added.State);
        Assert.Contains("Added Piranesi to Up next", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
        Assert.Contains("Piranesi", page.Find("[aria-label='Up next']").TextContent, StringComparison.Ordinal);
        Assert.Equal(DecemberClock.Today, added.Today);
        Assert.Contains("In Up next", page.Find("[data-work=OL20044034W]").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("[data-work=OL20044034W] .trove-book-add"));
    }

    [Fact]
    public void Finishing_with_no_rating_takes_an_earlier_rating_off()
    {
        library.Books.Add(FakeBookLibrary.Make("rated", "Rated Early", ["Author"], BookState.Reading, rating: 3m));
        var page = Render<Books>();

        page.Find("[data-book=rated] .trove-book-forward").Click();
        page.FindAll(".trove-dialog-actions button").Single(b => b.TextContent == "No rating").Click();

        var book = library.Books.Single(b => b.Id == "rated");
        Assert.Equal(BookState.Done, book.State);
        Assert.Null(book.Rating);
    }

    [Fact]
    public void Undo_puts_a_book_back_in_done_without_inventing_a_finish_day()
    {
        library.Books.Add(FakeBookLibrary.Make("undated", "No Date Read", ["Author"], BookState.Done));
        var page = Render<Books>();

        page.Find("[data-book=undated] .trove-menu-button").Click();
        page.FindAll("[data-book=undated] [role=menuitem]").First(b => b.TextContent.Contains("In progress", StringComparison.Ordinal)).Click();
        page.Find(".trove-undo button").Click();

        var book = library.Books.Single(b => b.Id == "undated");
        Assert.Equal(BookState.Done, book.State);
        Assert.Empty(book.Reads);
        Assert.True(library.Moves.Last().Request.KeepReads);
    }

    [Fact]
    public void Undoing_a_remove_of_a_finished_book_with_no_dates_brings_it_back_with_none()
    {
        library.Books.Add(FakeBookLibrary.Make("undated", "No Date Read", ["Author"], BookState.Done, workKey: "OL9W"));
        var page = Render<Books>();

        page.Find("[data-book=undated] .trove-menu-button").Click();
        page.Find("[data-book=undated] .trove-book-remove").Click();
        page.Find(".trove-undo button").Click();

        var back = library.Books.Single(b => b.Title == "No Date Read");
        Assert.Equal(BookState.Done, back.State);
        Assert.Empty(back.Reads);
    }

    [Fact]
    public void Undoing_a_remove_brings_the_spot_back_on_the_book_as_it_comes_back()
    {
        spots.Put(new ResumePoint(ResumeKind.Book, "dune", ResumeUnit.Page, 112, Earlier, "phone"));
        var page = Render<Books>();

        page.Find("[data-book=dune] .trove-menu-button").Click();
        page.Find("[data-book=dune] .trove-book-remove").Click();
        page.Find(".trove-undo button").Click();

        var back = library.Books.Single(b => b.Title == "Dune");
        var save = spots.Saves.Single();
        Assert.Equal((ResumeKind.Book, back.Id, ResumeUnit.Page, 112m, Earlier, "phone"),
            (save.Kind, save.ItemId, save.Request.Unit, save.Request.Value, save.Request.At, save.Request.Device));
        Assert.StartsWith("Page 112", page.Find($"[data-book={back.Id}] .trove-spot").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void An_undo_of_a_remove_that_stops_partway_shows_the_book_and_says_what_to_check()
    {
        library.Books.Add(FakeBookLibrary.Make("twice", "Read Twice", ["Author"], BookState.Done, workKey: "OL1W",
            reads: [new DateOnly(2026, 5, 1)], rating: 4m));
        var page = Render<Books>();
        page.Find("[data-book=twice] .trove-menu-button").Click();
        page.Find("[data-book=twice] .trove-book-remove").Click();

        library.MoveFailure = new HttpRequestException("CORA didn't answer.");
        page.Find(".trove-undo button").Click();

        var back = library.Books.Single(b => b.Title == "Read Twice");
        Assert.Single(page.FindAll($"[data-book={back.Id}]"));
        Assert.Contains("Read Twice is back, but not all of it saved", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void A_book_open_library_lacks_can_be_typed_in()
    {
        library.SearchAnswer = new BookSearchResponse("my zine", [], null);
        var page = Render<Books>();
        page.Find(".trove-add-open").Click();
        page.Find("#book-query").Input("my zine");
        page.Find("form[role=search]").Submit();

        Assert.Contains("Open Library has nothing", page.Find(".trove-book-none").TextContent, StringComparison.Ordinal);
        page.Find(".trove-book-type").Click();
        Assert.Equal("my zine", page.Find("#book-title").GetAttribute("value"));
        page.Find("#book-author").Input("Ann Author, Bo Second ");
        page.Find("#book-title").ParentElement!.ParentElement!.Submit();

        var added = library.Adds.Single();
        Assert.Equal("my zine", added.Title);
        Assert.Equal(["Ann Author", "Bo Second"], added.Authors);
        Assert.Null(added.WorkKey);
    }

    [Fact]
    public void Finishing_a_book_asks_for_a_rating_then_records_today_and_undo_takes_it_back()
    {
        var page = Render<Books>();

        page.Find("[data-book=dune] .trove-book-forward").Click();
        Assert.Empty(library.Moves);
        page.Find(".trove-dialog [role=slider]").KeyDown("End");
        page.FindAll(".trove-dialog-actions button").Single(b => b.TextContent == "Save").Click();

        Assert.Equal(("dune", new MoveBookRequest(BookState.Done, DecemberClock.Today)), library.Moves.Single());
        Assert.Equal(("dune", (decimal?)5m), library.Ratings.Single());
        Assert.Contains("Finished Dune, 5 stars", page.Find(".trove-undo").TextContent, StringComparison.Ordinal);
        Assert.Contains("Read Dec 3, 2026", page.Find("[data-book=dune]").TextContent, StringComparison.Ordinal);

        page.Find(".trove-undo button").Click();

        var dune = library.Books.Single(b => b.Id == "dune");
        Assert.Equal(BookState.Reading, dune.State);
        Assert.Empty(dune.Reads);
        Assert.Null(dune.Rating);
    }

    [Fact]
    public void An_undo_just_after_midnight_still_takes_back_the_finish()
    {
        var clock = new MovableClock(new DateTimeOffset(2026, 12, 3, 23, 59, 0, TimeSpan.Zero));
        Services.AddSingleton<TimeProvider>(clock);
        var page = Render<Books>();
        page.Find("[data-book=dune] .trove-book-forward").Click();
        page.FindAll(".trove-dialog-actions button").Single(b => b.TextContent == "Save").Click();

        clock.Now = new DateTimeOffset(2026, 12, 4, 0, 1, 0, TimeSpan.Zero);
        page.Find(".trove-undo button").Click();

        Assert.Equal(new MoveBookRequest(BookState.Reading, new DateOnly(2026, 12, 3)), library.Moves.Last().Request);
        Assert.Empty(library.Books.Single(b => b.Id == "dune").Reads);
    }

    [Fact]
    public void A_finish_whose_rating_fails_stays_finished_with_an_undo()
    {
        library.RateFailure = new HttpRequestException("CORA didn't answer.");
        var page = Render<Books>();

        page.Find("[data-book=dune] .trove-book-forward").Click();
        page.Find(".trove-dialog [role=slider]").KeyDown("End");
        page.FindAll(".trove-dialog-actions button").Single(b => b.TextContent == "Save").Click();

        Assert.Equal(BookState.Done, library.Books.Single(b => b.Id == "dune").State);
        Assert.Contains("Dune is finished, but its rating didn't save. CORA didn't answer.", page.Find(".trove-banner").TextContent, StringComparison.Ordinal);
        var toast = page.Find(".trove-undo").TextContent;
        Assert.Contains("Finished Dune", toast, StringComparison.Ordinal);
        Assert.DoesNotContain("stars", toast, StringComparison.Ordinal);
        Assert.NotNull(page.Find(".trove-undo button"));
    }

    [Fact]
    public void A_refresh_that_fails_keeps_the_books_and_says_so()
    {
        library.Lookup = new BookLookupStatus(2, null, null); // Refresh shows while covers are still being found.
        var page = Render<Books>();
        library.LoadFailure = "CORA didn't answer.";

        page.FindAll("button").Single(b => b.TextContent.Trim() == "Refresh").Click();

        Assert.Contains("Your books didn't refresh. CORA didn't answer.", page.Find(".trove-banner.is-error").TextContent, StringComparison.Ordinal);
        Assert.NotEmpty(page.FindAll("[data-book=dune]"));
    }

    [Fact]
    public void Owning_another_format_keeps_one_card()
    {
        var page = Render<Books>();

        page.Find("[data-book=kings] .trove-menu-button").Click();
        page.Find("[data-book=kings] [data-format=Print]").Click();

        Assert.Equal([BookFormat.Print, BookFormat.Audiobook], library.Books.Single(b => b.Id == "kings").Owned);
        Assert.Single(page.FindAll("[data-book=kings]"));
        page.Find("[data-book=kings] .trove-menu-button").Click();
        Assert.Equal("true", page.Find("[data-book=kings] [data-format=Print]").GetAttribute("aria-checked"));
    }

    [Fact]
    public void Undoing_a_remove_brings_back_the_column_rating_formats_and_every_read()
    {
        library.Books.Add(FakeBookLibrary.Make("twice", "Read Twice", ["Author"], BookState.Done, workKey: "OL1W",
            owned: [BookFormat.Ebook], reads: [new DateOnly(2026, 5, 1), new DateOnly(2024, 2, 2)], rating: 3.75m));
        var page = Render<Books>();

        page.Find("[data-book=twice] .trove-menu-button").Click();
        page.Find("[data-book=twice] .trove-book-remove").Click();
        Assert.DoesNotContain(library.Books, b => b.Title == "Read Twice");
        page.Find(".trove-undo button").Click();

        var back = library.Books.Single(b => b.Title == "Read Twice");
        Assert.Equal(BookState.Done, back.State);
        Assert.Equal([new DateOnly(2026, 5, 1), new DateOnly(2024, 2, 2)], back.Reads);
        Assert.Equal(3.75m, back.Rating);
        Assert.Equal([BookFormat.Ebook], back.Owned);
        Assert.Single(page.FindAll("[data-book=" + back.Id + "]"));
    }

    [Fact]
    public void The_cover_lookup_says_how_many_are_left_and_why_it_is_stuck()
    {
        library.Lookup = new BookLookupStatus(214, "Open Library is asking Trove to slow down.", DateTimeOffset.UtcNow);
        var page = Render<Books>();

        var banner = page.Find(".trove-book-lookup").TextContent;
        Assert.Contains("214 books still need a cover", banner, StringComparison.Ordinal);
        Assert.Contains("slow down", banner, StringComparison.Ordinal);
    }

    [Fact]
    public void A_raw_cover_lookup_failure_names_open_library_and_reads_plainly()
    {
        library.Lookup = new BookLookupStatus(3, "Response status code does not indicate success: 503 (Service Unavailable).", DateTimeOffset.UtcNow);
        var page = Render<Books>();

        var banner = page.Find(".trove-book-lookup").TextContent;
        Assert.Contains("Open Library didn't answer the last try.", banner, StringComparison.Ordinal);
        Assert.Contains("error 503", banner, StringComparison.Ordinal);
        Assert.DoesNotContain("Response status code", banner, StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_library_offers_the_imports()
    {
        library.Books.Clear();
        var page = Render<Books>();

        Assert.Equal(["library/books/import?from=goodreads", "library/books/import?from=audible"],
            page.FindAll(".trove-book-start a").Select(a => a.GetAttribute("href")));
    }

    [Fact]
    public void The_board_shows_before_the_spots_arrive()
    {
        spots.ListGate = new TaskCompletionSource();
        spots.Put(new ResumePoint(ResumeKind.Book, "dune", ResumeUnit.Page, 112, Earlier, "phone"));

        var page = Render<Books>();

        Assert.NotEmpty(page.FindAll("[data-book=dune]"));
        Assert.Empty(page.FindAll("[data-book=dune] .trove-spot"));

        page.InvokeAsync(() => spots.ListGate.SetResult());
        page.WaitForAssertion(() => Assert.Equal("Page 112", page.Find("[data-book=dune] .trove-spot").TextContent));
    }

    [Fact]
    public void Undoing_a_first_spot_leaves_a_newer_one_saved_meanwhile_on_another_device()
    {
        var page = Render<Books>();
        WhereYouAre(page, "dune");
        page.Find("#spot-value").Input("150");
        page.Find(".trove-spot-form").Submit();

        var newer = new ResumePoint(ResumeKind.Book, "dune", ResumeUnit.Page, 200, new DateTimeOffset(2026, 12, 3, 18, 0, 0, TimeSpan.Zero), "phone");
        spots.Put(newer);
        page.Find(".trove-undo button").Click();

        Assert.Empty(spots.Deletes);
        Assert.Equal(newer, spots.Find(ResumeKind.Book, "dune"));
        Assert.Equal("Page 200", page.Find("[data-book=dune] .trove-spot").TextContent);
        Assert.Equal("A newer spot was saved for Dune meanwhile, so it stays: Page 200 · from your phone", page.Find("[role=alert] span").TextContent);
    }

    [Fact]
    public void Undoing_an_edit_puts_the_old_spot_back_when_nothing_newer_came()
    {
        var old = new ResumePoint(ResumeKind.Book, "dune", ResumeUnit.Page, 112, Earlier, "phone");
        spots.Put(old);
        var page = Render<Books>();
        WhereYouAre(page, "dune");
        page.Find("#spot-value").Input("150");
        page.Find(".trove-spot-form").Submit();

        page.Find(".trove-undo button").Click();

        Assert.Equal(old, spots.Find(ResumeKind.Book, "dune"));
        Assert.Equal("Page 112", page.Find("[data-book=dune] .trove-spot").TextContent);
    }

    [Fact]
    public void Undoing_a_clear_leaves_a_spot_saved_meanwhile_on_another_device()
    {
        spots.Put(new ResumePoint(ResumeKind.Book, "dune", ResumeUnit.Page, 112, Earlier, "phone"));
        var page = Render<Books>();
        WhereYouAre(page, "dune");
        page.Find(".trove-spot-clear").Click();

        var newer = new ResumePoint(ResumeKind.Book, "dune", ResumeUnit.Page, 200, new DateTimeOffset(2026, 12, 3, 18, 0, 0, TimeSpan.Zero), "phone");
        spots.Put(newer);
        page.Find(".trove-undo button").Click();

        Assert.Equal(newer, spots.Find(ResumeKind.Book, "dune"));
        Assert.Equal("Page 200", page.Find("[data-book=dune] .trove-spot").TextContent);
    }
}

public sealed class ImportBooksTests : BunitContext
{
    private readonly FakeBookLibrary library = new();

    public ImportBooksTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IBookLibrary>(library);
    }

    private const string Export =
        "Book Id,Title,Author,Additional Authors,ISBN,ISBN13,My Rating,Binding,Date Read,Date Added,Exclusive Shelf,Read Count,Owned Copies\n"
        + "1,Dune,Frank Herbert,,,,5,Paperback,2026/03/04,2025/01/01,read,1,0\n"
        + "2,Piranesi,Susanna Clarke,,,,0,Hardcover,,2026/01/01,to-read,0,0\n"
        + "3,,Nobody,,,,0,,,,to-read,0,0\n";

    [Fact]
    public void A_file_is_previewed_as_a_dry_run_then_imported()
    {
        library.ImportAnswer = new ImportBooksResult(false, 1, 1, 0, 0, [new ImportColumnCount(BookState.New, 1)]);
        var page = Render<ImportBooks>();

        page.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText(Export, "goodreads_library_export.csv"));

        var dryRun = library.Imports.Single();
        Assert.True(dryRun.DryRun);
        Assert.Equal(BookSource.Goodreads, dryRun.Source);
        Assert.Equal(["Dune", "Piranesi"], dryRun.Rows.Select(r => r.Title));
        var preview = page.Find(".trove-import-preview").TextContent;
        Assert.Contains("goodreads_library_export.csv: 2 books", preview, StringComparison.Ordinal);
        Assert.Contains("1 new to Trove: 1 to Backlog", preview, StringComparison.Ordinal);
        Assert.Contains("1 rows left out", preview, StringComparison.Ordinal);

        page.Find(".trove-import-go").Click();

        Assert.False(library.Imports[1].DryRun);
        Assert.Contains("Added 1 book (1 to Backlog), and filled in 1 book you already had.", page.Find(".trove-import-result").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void The_wrong_file_says_how_to_get_the_right_one_and_sends_nothing()
    {
        var page = Render<ImportBooks>();

        page.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText("Name,Email\nA,b\n", "contacts.csv"));

        Assert.Contains("doesn't look like a Goodreads export", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Empty(library.Imports);
    }

    [Fact]
    public void Audible_is_chosen_from_the_address_and_marks_audiobooks()
    {
        var navigation = Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
        navigation.NavigateTo("library/books/import?from=audible");
        var page = Render<ImportBooks>();

        Assert.Equal("true", page.Find("[data-source=Audible]").GetAttribute("aria-checked"));
        page.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText(
            "Title,Authors,ASIN,Progress\nProject Hail Mary,Andy Weir,B08G9PRS1K,Finished\n", "library.csv"));

        var row = library.Imports.Single().Rows.Single();
        Assert.Equal(BookSource.Audible, library.Imports.Single().Source);
        Assert.Equal([BookFormat.Audiobook], row.Owned);
    }

    [Fact]
    public void Going_back_to_goodreads_in_the_address_selects_it_and_drops_the_audible_file()
    {
        var navigation = Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
        navigation.NavigateTo("library/books/import?from=audible");
        var page = Render<ImportBooks>();
        page.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText(
            "Title,Authors,ASIN,Progress\nProject Hail Mary,Andy Weir,B08G9PRS1K,Finished\n", "library.csv"));
        Assert.NotEmpty(page.FindAll(".trove-import-preview"));

        navigation.NavigateTo("library/books/import?from=goodreads");
        page.Render();

        Assert.Equal("true", page.Find("[data-source=Goodreads]").GetAttribute("aria-checked"));
        Assert.Empty(page.FindAll(".trove-import-preview"));
    }
}

public sealed class GoalsPageTests : BunitContext
{
    private readonly FakeBookLibrary library = new();

    public GoalsPageTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<TimeProvider>(new DecemberClock());
        Services.AddSingleton<IBookLibrary>(library);
    }

    [Fact]
    public void Setting_a_target_shows_progress_and_pace()
    {
        var page = Render<Goals>();

        Assert.Contains("How many books in 2026?", page.Find(".trove-goal-form").TextContent, StringComparison.Ordinal);
        page.Find("#goal-target").Input("12");
        page.Find(".trove-goal-form").Submit();

        Assert.Equal(12, library.Targets[2026]);
        Assert.Contains("1 of 12 books", page.Find(".trove-goal-count").TextContent, StringComparison.Ordinal);
        // Dec 3 is 337 days in: an even pace is 11 books, so one finished is 10 behind, with 11 to go in 5 weeks. What's
        // left leads; behind is the quiet note under it.
        Assert.Equal("11 books to go, about 2.2 a week.", page.Find(".trove-goal-line").TextContent);
        Assert.Equal("10 books behind an even pace for the year.", page.Find(".trove-goal-note").TextContent);
        Assert.Empty(page.FindAll(".is-behind"));
        Assert.Contains("The Hobbit", page.Find(".trove-goal-books").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Another_year_shows_its_own_books_and_says_how_it_ended()
    {
        library.Books.Add(FakeBookLibrary.Make("old", "Old Favourite", ["Someone"], BookState.Done, reads: [new DateOnly(2025, 6, 1)]));
        library.Targets[2025] = 3;
        var page = Render<Goals>();

        page.Find(".trove-year-back").Click();

        Assert.Equal("2025", page.Find(".trove-year-label").TextContent);
        Assert.Contains("Old Favourite", page.Find(".trove-goal-books").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("The Hobbit", page.Find(".trove-goal-books").TextContent, StringComparison.Ordinal);
        Assert.Equal("2 books short of the goal.", page.Find(".trove-goal-line").TextContent);
    }
}

public sealed class HttpBookLibraryTests
{
    [Fact]
    public async Task A_404_on_import_or_goals_says_the_module_is_older_and_on_one_book_that_it_has_gone()
    {
        var library = new Trove.UI.Books.HttpBookLibrary(new HttpClient(new NotFound()) { BaseAddress = new Uri("http://localhost/trove/") });

        var import = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            library.ImportAsync(new ImportBooksRequest(BookSource.Goodreads, [new ImportBookRow("Dune", ["Frank Herbert"], BookState.New)])));
        Assert.Contains("doesn't have books yet", import.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<InvalidOperationException>(() => library.SetGoalAsync(2026, 12));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => library.RateAsync("gone", 3m));
    }

    private sealed class NotFound : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
    }
}

public sealed class BookSpotNumberTests
{
    [Theory]
    [InlineData("1,200", ResumeUnit.Page, "1200")]
    [InlineData("1.200", ResumeUnit.Page, "1200")]
    [InlineData("12,345", ResumeUnit.Page, "12345")]
    [InlineData("112", ResumeUnit.Page, "112")]
    [InlineData("12.5", ResumeUnit.Page, "12.5")]
    [InlineData("37,5%", ResumeUnit.Percent, "37.5")]
    [InlineData("38 %", ResumeUnit.Percent, "38")]
    public void A_page_drops_thousands_separators_and_a_percent_takes_a_decimal_comma(string typed, ResumeUnit unit, string number) =>
        Assert.Equal(number, Trove.UI.Books.BookSpotDialog.SpotNumber(typed, unit));
}
