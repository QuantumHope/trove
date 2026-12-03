using Trove.Core.Books;

namespace Trove.Tests;

/// <summary>An in-memory stand-in for CORA's books, following the module's rules for moves and reads.</summary>
internal sealed class FakeBookLibrary : IBookLibrary
{
    public static readonly DateTimeOffset Added = DateTimeOffset.Parse("2026-11-20T12:00:00Z", System.Globalization.CultureInfo.InvariantCulture);

    private int next = 100;

    public List<Book> Books { get; } =
    [
        Make("dune", "Dune", ["Frank Herbert"], BookState.Reading, coverId: 11481354, workKey: "OL893415W", year: 1965),
        Make("kings", "The Way of Kings", ["Brandon Sanderson"], BookState.ReadNext, owned: [BookFormat.Audiobook]),
        Make("hobbit", "The Hobbit", ["J.R.R. Tolkien"], BookState.Done, reads: [new DateOnly(2026, 3, 4)], rating: 4.5m),
        Make("wishlist", "Piranesi", ["Susanna Clarke"], BookState.New),
    ];

    public BookLookupStatus Lookup { get; set; } = new(0, null, null);

    public string? LoadFailure { get; set; }

    public BookSearchResponse? SearchAnswer { get; set; }

    public List<string> Searches { get; } = [];

    public List<AddBookRequest> Adds { get; } = [];

    public List<(string Id, MoveBookRequest Request)> Moves { get; } = [];

    public List<(string Id, decimal? Rating)> Ratings { get; } = [];

    public List<ImportBooksRequest> Imports { get; } = [];

    public ImportBooksResult ImportAnswer { get; set; } =
        new(false, 2, 1, 0, 0, [new ImportColumnCount(BookState.New, 1), new ImportColumnCount(BookState.Done, 1)]);

    public Dictionary<int, int?> Targets { get; } = [];

    public static Book Make(
        string id, string title, IReadOnlyList<string> authors, BookState state, long? coverId = null, string? workKey = null,
        int? year = null, IReadOnlyList<BookFormat>? owned = null, IReadOnlyList<DateOnly>? reads = null, decimal? rating = null) =>
        new(id, title, authors, year, coverId, workKey, null, null, state, rating, owned ?? [], reads ?? [], Added,
            coverId is null ? BookMatch.Pending : BookMatch.Matched);

    public Task<BookBoard> GetBoardAsync(CancellationToken cancellationToken = default) =>
        LoadFailure is { } failure
            ? Task.FromException<BookBoard>(new HttpRequestException(failure))
            : Task.FromResult(new BookBoard([.. Books], Lookup));

    public Task<BookSearchResponse> SearchAsync(string query, CancellationToken cancellationToken = default)
    {
        Searches.Add(query);
        return Task.FromResult(SearchAnswer ?? new BookSearchResponse(query, [], null));
    }

    public Task<AddBookResult> AddAsync(AddBookRequest request, CancellationToken cancellationToken = default)
    {
        Adds.Add(request);
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new ArgumentException("Give the book's title.");
        }

        if (request.WorkKey is not null && Books.FirstOrDefault(b => b.WorkKey == request.WorkKey) is { } existing)
        {
            return Task.FromResult(new AddBookResult(existing, AlreadySaved: true));
        }

        var book = new Book($"b{next++}", request.Title, request.Authors ?? [], request.FirstPublishYear, request.CoverId, request.WorkKey,
            request.Isbn, request.Pages, BookState.New, null, request.Owned ?? [], [], Added, BookMatch.Pending);
        book = Moved(book, request.State, request.Today ?? new DateOnly(2026, 12, 3));
        Books.Insert(0, book);
        return Task.FromResult(new AddBookResult(book, false));
    }

    /// <summary>When set, every move fails with it, as a dropped connection would.</summary>
    public Exception? MoveFailure { get; set; }

    public Task<Book> MoveAsync(string id, MoveBookRequest request, CancellationToken cancellationToken = default)
    {
        Moves.Add((id, request));
        if (MoveFailure is not null)
        {
            throw MoveFailure;
        }

        var book = Find(id);
        var moved = request.KeepReads ? book with { State = request.State } : Moved(book, request.State, request.Today ?? new DateOnly(2026, 12, 3));
        Replace(moved);
        return Task.FromResult(moved);
    }

    /// <summary>When set, every rating fails with it.</summary>
    public Exception? RateFailure { get; set; }

    public Task<Book> RateAsync(string id, decimal? rating, CancellationToken cancellationToken = default)
    {
        Ratings.Add((id, rating));
        if (RateFailure is not null)
        {
            throw RateFailure;
        }

        var rated = Find(id) with { Rating = rating };
        Replace(rated);
        return Task.FromResult(rated);
    }

    public Task<Book> SetOwnedAsync(string id, IReadOnlyList<BookFormat> owned, CancellationToken cancellationToken = default)
    {
        var book = Find(id) with { Owned = [.. owned] };
        Replace(book);
        return Task.FromResult(book);
    }

    public Task RemoveAsync(string id, CancellationToken cancellationToken = default)
    {
        Books.Remove(Find(id));
        return Task.CompletedTask;
    }

    public Task<ImportBooksResult> ImportAsync(ImportBooksRequest request, CancellationToken cancellationToken = default)
    {
        Imports.Add(request);
        return Task.FromResult(ImportAnswer with { DryRun = request.DryRun });
    }

    public Task<BookGoal> GetGoalAsync(int year, CancellationToken cancellationToken = default) => Task.FromResult(Goal(year));

    public Task<BookGoal> SetGoalAsync(int year, int? target, CancellationToken cancellationToken = default)
    {
        Targets[year] = target;
        return Task.FromResult(Goal(year));
    }

    private BookGoal Goal(int year) =>
        new(year, Targets.GetValueOrDefault(year),
            [.. Books.Where(b => b.Reads.Any(r => r.Year == year))
                .Select(b => new GoalBook(b, b.Reads.Where(r => r.Year == year).Max()))
                .OrderByDescending(g => g.Finished)]);

    private Book Find(string id) => Books.FirstOrDefault(b => b.Id == id) ?? throw new KeyNotFoundException("That book isn't in Trove any more.");

    private void Replace(Book book) => Books[Books.FindIndex(b => b.Id == book.Id)] = book;

    // The module's rule: into Done records the day once; out of Done takes back a read on that day.
    private static Book Moved(Book book, BookState to, DateOnly day)
    {
        IReadOnlyList<DateOnly> reads = book.Reads;
        if (to == BookState.Done && book.State != BookState.Done && !reads.Contains(day))
        {
            reads = [.. new[] { day }.Concat(reads).OrderByDescending(d => d)];
        }
        else if (book.State == BookState.Done && to != BookState.Done)
        {
            reads = [.. reads.Where(d => d != day)];
        }

        return book with { State = to, Reads = reads };
    }
}
