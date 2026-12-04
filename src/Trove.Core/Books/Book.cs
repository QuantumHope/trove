using System.Text.Json.Serialization;

namespace Trove.Core.Books;

/// <summary>Where a book sits. The same five columns and wire names as the reading list (<see cref="Articles.ReadState"/>).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<BookState>))]
public enum BookState
{
    New,
    ReadNext,
    Reading,
    Done,
    Ignored,
}

/// <summary>A format you own a book in. Owning more than one doesn't make two books.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<BookFormat>))]
public enum BookFormat
{
    Print,
    Ebook,
    Audiobook,
}

/// <summary>Whether CORA has matched the book to a work on Open Library, which is where its cover and year come from.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<BookMatch>))]
public enum BookMatch
{
    Pending,
    Matched,
    NotFound,
}

/// <summary>Where an imported list of books came from.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<BookSource>))]
public enum BookSource
{
    Goodreads,
    Audible,
}

public static class BookStates
{
    /// <summary>The board's columns, in order. Skipped books are kept out of the way.</summary>
    public static IReadOnlyList<BookState> Columns { get; } = [BookState.New, BookState.ReadNext, BookState.Reading, BookState.Done];

    public static IReadOnlyList<BookState> All { get; } = [.. Columns, BookState.Ignored];

    /// <summary>The same five words as every other kind.</summary>
    public static string Label(this BookState state) => state switch
    {
        BookState.New => "Backlog",
        BookState.ReadNext => "Up next",
        BookState.Reading => "In progress",
        BookState.Done => "Done",
        BookState.Ignored => "Skipped",
        _ => state.ToString(),
    };

    /// <summary>The card's one-tap move: the next step along, or null when it's finished.</summary>
    public static (BookState To, string Label)? Forward(this BookState state) => state switch
    {
        BookState.New => (BookState.ReadNext, "Up next"),
        BookState.ReadNext => (BookState.Reading, "Start reading"),
        BookState.Reading => (BookState.Done, "Mark done"),
        BookState.Ignored => (BookState.New, "Restore"),
        _ => null,
    };

    public static string Label(this BookFormat format) => format switch
    {
        BookFormat.Print => "Print",
        BookFormat.Ebook => "Ebook",
        BookFormat.Audiobook => "Audiobook",
        _ => format.ToString(),
    };

    public static IReadOnlyList<BookFormat> Formats { get; } = [BookFormat.Print, BookFormat.Ebook, BookFormat.Audiobook];
}

/// <summary>A book in Trove. The fields match CORA's Trove module (<c>CORA.Trove.Books.Book</c>) one for one.</summary>
/// <param name="CoverId">Open Library's cover id; see <see cref="Covers"/>.</param>
/// <param name="Reads">The days you finished it, newest first. A reread adds a day.</param>
/// <param name="Rating">0.25 to 5 stars in quarter steps, or null.</param>
public sealed record Book(
    string Id,
    string Title,
    IReadOnlyList<string> Authors,
    int? FirstPublishYear,
    long? CoverId,
    string? WorkKey,
    string? Isbn,
    int? Pages,
    BookState State,
    decimal? Rating,
    IReadOnlyList<BookFormat> Owned,
    IReadOnlyList<DateOnly> Reads,
    DateTimeOffset AddedAt,
    BookMatch Match)
{
    /// <summary>"Brandon Sanderson", "A and B", or "A, B and 2 more".</summary>
    public string AuthorLine => Books.AuthorLine.Of(Authors);

    /// <summary>The page on Open Library, for the link back its covers ask for.</summary>
    public string? OpenLibraryUrl => WorkKey is null ? null : $"https://openlibrary.org/works/{WorkKey}";
}

/// <summary>How the Open Library lookup stands: books still waiting for a cover, and why the last try failed, if it did.</summary>
public sealed record BookLookupStatus(int Pending, string? LastError, DateTimeOffset? LastErrorAt);

public sealed record BookBoard(IReadOnlyList<Book> Books, BookLookupStatus Lookup);

/// <summary>One work Open Library found. <paramref name="SavedId"/> is the book already in Trove for it, if there is one.</summary>
public sealed record BookSearchResult(
    string WorkKey,
    string Title,
    IReadOnlyList<string> Authors,
    int? FirstPublishYear,
    long? CoverId,
    int? EditionCount,
    string? Isbn,
    int? Pages,
    string? SavedId)
{
    public string AuthorLine => Books.AuthorLine.Of(Authors);
}

/// <summary>What a search found. <paramref name="Error"/> says why Open Library couldn't be asked; the list is empty then.</summary>
public sealed record BookSearchResponse(string Query, IReadOnlyList<BookSearchResult> Results, string? Error);

/// <summary>
/// A search result as received, or a title and authors typed by hand. <paramref name="State"/> is the column it lands in;
/// <paramref name="Today"/> is your own date, recorded as the finish day when that column is Done.
/// </summary>
public sealed record AddBookRequest(
    string? Title,
    IReadOnlyList<string>? Authors,
    string? WorkKey = null,
    int? FirstPublishYear = null,
    long? CoverId = null,
    string? Isbn = null,
    int? Pages = null,
    BookState State = BookState.ReadNext,
    IReadOnlyList<BookFormat>? Owned = null,
    DateOnly? Today = null)
{
    public static AddBookRequest From(BookSearchResult result, BookState state = BookState.ReadNext) =>
        new(result.Title, result.Authors, result.WorkKey, result.FirstPublishYear, result.CoverId, result.Isbn, result.Pages, state);
}

public sealed record AddBookResult(Book Book, bool AlreadySaved);

/// <summary>
/// A move to another column. <paramref name="Today"/> is your own date, used when the move records a read.
/// <paramref name="KeepReads"/> moves without adding or taking away a finish day, for Undo and restoring a removed book.
/// </summary>
public sealed record MoveBookRequest(BookState State, DateOnly? Today = null, bool KeepReads = false);

public sealed record RateBookRequest(decimal? Rating);

public sealed record SetOwnedRequest(IReadOnlyList<BookFormat> Owned);

/// <summary>One row of an export, read here in the app. CORA never sees the file itself.</summary>
public sealed record ImportBookRow(
    string? Title,
    IReadOnlyList<string>? Authors,
    BookState State,
    string? Isbn = null,
    string? Asin = null,
    string? GoodreadsId = null,
    decimal? Rating = null,
    DateOnly? Finished = null,
    DateOnly? Added = null,
    IReadOnlyList<BookFormat>? Owned = null,
    int? Pages = null,
    int? FirstPublishYear = null);

/// <param name="DryRun">True to see what would happen without changing anything, for the preview.</param>
public sealed record ImportBooksRequest(BookSource Source, IReadOnlyList<ImportBookRow> Rows, bool DryRun = false);

public sealed record ImportColumnCount(BookState State, int Count);

/// <summary>What an import did, or would do in a dry run.</summary>
public sealed record ImportBooksResult(
    bool DryRun,
    int Added,
    int Updated,
    int Unchanged,
    int Skipped,
    IReadOnlyList<ImportColumnCount> AddedTo);

/// <summary>One book finished in a goal's year, on the day it was finished.</summary>
public sealed record GoalBook(Book Book, DateOnly Finished);

/// <summary>The books goal for one year: the target, if set, and the books finished that year, each once.</summary>
public sealed record BookGoal(int Year, int? Target, IReadOnlyList<GoalBook> Finished);

/// <summary>A target of null takes the goal away.</summary>
public sealed record SetBookGoalRequest(int? Target);
