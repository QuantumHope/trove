using Trove.Core.Books;

namespace Trove.Tests;

public sealed class BookExportTests
{
    private const string GoodreadsHeader =
        "Book Id,Title,Author,Author l-f,Additional Authors,ISBN,ISBN13,My Rating,Average Rating,Publisher,Binding,Number of Pages,Year Published,Original Publication Year,Date Read,Date Added,Bookshelves,Bookshelves with positions,Exclusive Shelf,My Review,Spoiler,Private Notes,Read Count,Owned Copies";

    [Fact]
    public void A_goodreads_export_maps_shelves_ratings_dates_and_isbns()
    {
        var text = "﻿" + GoodreadsHeader + "\n"
            + "234225,\"Dune (Dune, #1)\",Frank Herbert,\"Herbert, Frank\",,\"=\"\"0441172717\"\"\",\"=\"\"9780441172719\"\"\",5,4.27,Ace,Paperback,604,1990,1965,2026/03/04,2025/12/01,,,read,\"Loved it.\nSecond line, with a comma.\",,,2,1\n"
            + "7235533,The Way of Kings,Brandon Sanderson,\"Sanderson, Brandon\",\"Kate Reading, Michael Kramer\",=\"\",=\"\",0,4.65,Tor,Audible Audio,,2010,2010,,2026/01/02,to-read,to-read (#3),to-read,,,,0,0\n"
            + "1,Currently,Someone,,,,,3,,,Kindle Edition,,,,,,,,currently-reading,,,,0,1\n";

        var export = BookExports.Read(text, BookSource.Goodreads);

        Assert.Equal(ExportLayout.Goodreads, export.Layout);
        Assert.Equal(3, export.Rows.Count);

        var dune = export.Rows[0];
        Assert.Equal("Dune (Dune, #1)", dune.Title);
        Assert.Equal(["Frank Herbert"], dune.Authors);
        Assert.Equal(BookState.Done, dune.State);
        Assert.Equal("9780441172719", dune.Isbn);
        Assert.Equal("234225", dune.GoodreadsId);
        Assert.Equal(5m, dune.Rating);
        Assert.Equal(new DateOnly(2026, 3, 4), dune.Finished);
        Assert.Equal(new DateOnly(2025, 12, 1), dune.Added);
        Assert.Equal(604, dune.Pages);
        Assert.Equal(1965, dune.FirstPublishYear);
        Assert.Equal([BookFormat.Print], dune.Owned);

        // No rating is 0 in Goodreads; an edition shelved isn't one owned.
        var kings = export.Rows[1];
        Assert.Equal(BookState.New, kings.State);
        Assert.Null(kings.Rating);
        Assert.Null(kings.Isbn);
        Assert.Null(kings.Owned);
        Assert.Equal(["Brandon Sanderson", "Kate Reading", "Michael Kramer"], kings.Authors);

        Assert.Equal(BookState.Reading, export.Rows[2].State);
        Assert.Equal([BookFormat.Ebook], export.Rows[2].Owned);
    }

    [Fact]
    public void A_goodreads_style_file_from_audible_counts_every_book_as_an_owned_audiobook()
    {
        var text = GoodreadsHeader + "\n,Project Hail Mary,Andy Weir,,,,,0,,,,,,,,,,,read,,,,1,0\n";

        var row = Assert.Single(BookExports.Read(text, BookSource.Audible).Rows);

        Assert.Equal([BookFormat.Audiobook], row.Owned);
        Assert.Equal(BookState.Done, row.State);
    }

    [Fact]
    public void The_extractors_goodreads_style_file_takes_the_shelf_from_bookshelves()
    {
        // The columns Audible Library Extractor writes for its Goodreads layout: no Exclusive Shelf, and the shelf is the
        // first word of Bookshelves.
        const string text = "Date Read,My Review,Title,Bookshelves,Author,Publisher,My Rating,Average Rating,Binding,"
            + "Year Published,Date Added,ISBN,ISBN13,ASIN\r\n"
            + ",,Project Hail Mary,read audible audiobook science-fiction,Andy Weir,Audible Studios,5,4.8,Audible Audio,2021,2026-12-03,,,B08G9PRS1K\r\n"
            + ",,Leviathan Wakes,currently-reading audible audiobook,James S. A. Corey,Recorded Books,,4.5,Audible Audio,2011,2026-12-03,,,B0057DN2NG\r\n"
            + ",,Dune,to-read audible audiobook,Frank Herbert,Macmillan,,4.6,Audible Audio,2007,2026-12-03,,,B002V1OF70\r\n";

        var export = BookExports.Read(text, BookSource.Audible);

        Assert.Equal(ExportLayout.Goodreads, export.Layout);
        Assert.Equal([BookState.Done, BookState.Reading, BookState.New], export.Rows.Select(r => r.State));
        Assert.Equal("B08G9PRS1K", export.Rows[0].Asin);
        Assert.Equal(5m, export.Rows[0].Rating);
        Assert.All(export.Rows, r => Assert.Equal([BookFormat.Audiobook], r.Owned));
    }

    [Fact]
    public void Audible_library_extractor_columns_are_read_by_name()
    {
        const string text = "Title,Subtitle,Authors,Narrators,ASIN,ISBN 13,Progress,My rating,Added,Release date\n"
            + "Project Hail Mary,,Andy Weir,Ray Porter,B08G9PRS1K,9780593135204,Finished,5,2021-05-04,2021-05-04\n"
            + "Leviathan Wakes,,\"James S. A. Corey\",Jefferson Mays,B0057DN2NG,,4h 12m left,,2023-01-09,2011\n"
            + "Untitled,,,,B000,,,,,\n"
            + ",,Nobody,,B001,,,,,\n";

        var export = BookExports.Read(text, BookSource.Audible);

        Assert.Equal(ExportLayout.AudibleLibraryExtractor, export.Layout);
        Assert.Equal(3, export.Rows.Count);
        Assert.Equal(1, export.RowsWithoutTitle);
        Assert.Equal(BookState.Done, export.Rows[0].State);
        Assert.Equal("B08G9PRS1K", export.Rows[0].Asin);
        Assert.Equal("9780593135204", export.Rows[0].Isbn);
        Assert.Equal(5m, export.Rows[0].Rating);
        Assert.Equal(2021, export.Rows[0].FirstPublishYear);
        Assert.Equal([BookFormat.Audiobook], export.Rows[0].Owned);
        Assert.Equal(BookState.Reading, export.Rows[1].State);
        Assert.Equal(2011, export.Rows[1].FirstPublishYear);
        Assert.Equal(BookState.New, export.Rows[2].State);
    }

    [Fact]
    public void A_file_that_is_not_an_export_says_where_to_get_one()
    {
        var wrong = Assert.Throws<FormatException>(() => BookExports.Read("Name,Email\nA,b\n", BookSource.Goodreads));
        Assert.Contains("Export library", wrong.Message, StringComparison.Ordinal);

        Assert.Throws<FormatException>(() => BookExports.Read("", BookSource.Audible));
    }

    [Fact]
    public void Quoted_fields_hold_commas_line_breaks_and_quotes()
    {
        var rows = Csv.Rows("a,\"b, c\",\"d\"\"e\"\r\n\"multi\nline\",x\n\n").ToList();

        Assert.Equal(2, rows.Count);
        Assert.Equal(["a", "b, c", "d\"e"], rows[0]);
        Assert.Equal(["multi\nline", "x"], rows[1]);
    }
}

public sealed class GoalPaceTests
{
    [Fact]
    public void Pace_compares_books_finished_with_an_even_spread_through_the_year()
    {
        // July 2 is half way through 2026 (day 183 of 365).
        var half = GoalPace.For(2026, 24, 14, new DateOnly(2026, 7, 2));
        Assert.Equal(2, half.Ahead);
        Assert.Equal("2 books ahead", half.Line);

        Assert.Equal("1 book behind", GoalPace.For(2026, 24, 11, new DateOnly(2026, 7, 2)).Line);
        Assert.Equal("On pace", GoalPace.For(2026, 24, 12, new DateOnly(2026, 7, 2)).Line);
        Assert.Equal("Goal reached", GoalPace.For(2026, 24, 24, new DateOnly(2026, 7, 2)).Line);
    }

    [Fact]
    public void Half_a_book_ahead_or_behind_counts_as_one_either_way()
    {
        // July 1, 2028 is day 183 of a leap year: exactly half way, so a goal of 3 expects 1.5 books.
        var half = new DateOnly(2028, 7, 1);
        Assert.Equal("1 book ahead", GoalPace.For(2028, 3, 2, half).Line);
        Assert.Equal("1 book behind", GoalPace.For(2028, 3, 1, half).Line);
    }

    [Fact]
    public void A_past_year_is_all_the_way_through_and_a_future_one_not_started()
    {
        Assert.Equal(1, GoalPace.For(2025, 10, 4, new DateOnly(2026, 2, 1)).YearFraction);
        Assert.Equal(0, GoalPace.For(2027, 10, 0, new DateOnly(2026, 2, 1)).YearFraction);
    }

    [Fact]
    public void Author_lines_stay_short()
    {
        Assert.Equal("", AuthorLine.Of([]));
        Assert.Equal("A and B", AuthorLine.Of(["A", "B"]));
        Assert.Equal("A, B and 3 more", AuthorLine.Of(["A", "B", "C", "D", "E"]));
    }
}
