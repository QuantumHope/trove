namespace Trove.Core.Books;

/// <summary>Your books and the books goal, kept by CORA's Trove module.</summary>
public interface IBookLibrary
{
    Task<BookBoard> GetBoardAsync(CancellationToken cancellationToken = default);

    /// <summary>Open Library's works for words you typed. A failed search comes back with <see cref="BookSearchResponse.Error"/> set.</summary>
    Task<BookSearchResponse> SearchAsync(string query, CancellationToken cancellationToken = default);

    /// <exception cref="ArgumentException">No title.</exception>
    Task<AddBookResult> AddAsync(AddBookRequest request, CancellationToken cancellationToken = default);

    /// <exception cref="KeyNotFoundException">No such book.</exception>
    Task<Book> MoveAsync(string id, MoveBookRequest request, CancellationToken cancellationToken = default);

    /// <exception cref="KeyNotFoundException">No such book.</exception>
    Task<Book> RateAsync(string id, decimal? rating, CancellationToken cancellationToken = default);

    /// <exception cref="KeyNotFoundException">No such book.</exception>
    Task<Book> SetOwnedAsync(string id, IReadOnlyList<BookFormat> owned, CancellationToken cancellationToken = default);

    /// <exception cref="KeyNotFoundException">No such book.</exception>
    Task RemoveAsync(string id, CancellationToken cancellationToken = default);

    /// <exception cref="InvalidOperationException">CORA refused the rows; the message says why.</exception>
    Task<ImportBooksResult> ImportAsync(ImportBooksRequest request, CancellationToken cancellationToken = default);

    Task<BookGoal> GetGoalAsync(int year, CancellationToken cancellationToken = default);

    Task<BookGoal> SetGoalAsync(int year, int? target, CancellationToken cancellationToken = default);
}
