using Trove.Core.Books;

namespace Trove.UI.Books;

/// <summary>Puts a removed book back as it was: its column, the formats you own, your rating and every day you finished it.</summary>
public static class BookRestore
{
    public static async Task<Book> RestoreAsync(IBookLibrary library, Book book, CancellationToken cancellationToken = default)
    {
        var added = await library.AddAsync(
            new AddBookRequest(book.Title, book.Authors, book.WorkKey, book.FirstPublishYear, book.CoverId, book.Isbn, book.Pages,
                BookState.New, book.Owned),
            cancellationToken);
        var back = added.Book;

        try
        {
            // Each move into Done records the day it's given. Between reads, and at the end, the book moves keeping its
            // reads as they are, so a book in Done with no finish day comes back with none. Oldest first.
            var reads = book.Reads.OrderBy(d => d).ToList();
            for (var i = 0; i < reads.Count; i++)
            {
                back = await library.MoveAsync(back.Id, new MoveBookRequest(BookState.Done, reads[i]), cancellationToken);
                if (i < reads.Count - 1)
                {
                    back = await library.MoveAsync(back.Id, new MoveBookRequest(BookState.Reading, KeepReads: true), cancellationToken);
                }
            }

            if (back.State != book.State)
            {
                back = await library.MoveAsync(back.Id, new MoveBookRequest(book.State, KeepReads: true), cancellationToken);
            }

            if (book.Rating != back.Rating)
            {
                back = await library.RateAsync(back.Id, book.Rating, cancellationToken);
            }

            return back;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new BookRestoreIncompleteException(back, ex);
        }
    }
}

/// <summary>The book is back in Trove, but a later step failed, so its column, finish days or rating may not be.</summary>
public sealed class BookRestoreIncompleteException(Book restored, Exception inner)
    : InvalidOperationException($"{restored.Title} is back, but not all of it saved: {inner.Message} Check its column, rating and finish days.", inner)
{
    public Book Restored { get; } = restored;
}
