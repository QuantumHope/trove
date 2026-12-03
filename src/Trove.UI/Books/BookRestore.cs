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

        // Each move into Done records the day it's given; a move out of Done takes back only a read on the day it's
        // given, so moving out "on" a day with no read keeps them all. Oldest first, ending where the book was.
        var never = DateOnly.MinValue;
        var reads = book.Reads.OrderBy(d => d).ToList();
        for (var i = 0; i < reads.Count; i++)
        {
            back = await library.MoveAsync(back.Id, new MoveBookRequest(BookState.Done, reads[i]), cancellationToken);
            if (i < reads.Count - 1 || book.State != BookState.Done)
            {
                back = await library.MoveAsync(back.Id, new MoveBookRequest(i < reads.Count - 1 ? BookState.Reading : book.State, never), cancellationToken);
            }
        }

        if (back.State != book.State)
        {
            back = await library.MoveAsync(back.Id, new MoveBookRequest(book.State, never), cancellationToken);
        }

        if (book.Rating != back.Rating)
        {
            back = await library.RateAsync(back.Id, book.Rating, cancellationToken);
        }

        return back;
    }
}
