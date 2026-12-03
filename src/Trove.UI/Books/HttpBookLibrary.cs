using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Trove.Core.Books;

namespace Trove.UI.Books;

/// <summary>Books and the books goal through CORA's <c>/trove/api/books</c> and <c>/trove/api/goals/books</c> routes.</summary>
public sealed class HttpBookLibrary(HttpClient http) : IBookLibrary
{
    public async Task<BookBoard> GetBoardAsync(CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<BookBoard>("api/books", cancellationToken)
        ?? throw new InvalidOperationException("The server sent no books.");

    public async Task<BookSearchResponse> SearchAsync(string query, CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<BookSearchResponse>($"api/books/search?q={Uri.EscapeDataString(query)}", cancellationToken)
        ?? new BookSearchResponse(query, [], "The server sent no results.");

    public async Task<AddBookResult> AddAsync(AddBookRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync("api/books", request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            throw new ArgumentException(await ErrorAsync(response, "Trove couldn't add that book."));
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<AddBookResult>(cancellationToken)
            ?? throw new InvalidOperationException("The server sent no book.");
    }

    public async Task<Book> MoveAsync(string id, MoveBookRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync($"api/books/{Uri.EscapeDataString(id)}/move", request, cancellationToken);
        return await BookAsync(response, cancellationToken);
    }

    public async Task<Book> RateAsync(string id, decimal? rating, CancellationToken cancellationToken = default)
    {
        using var response = await http.PutAsJsonAsync($"api/books/{Uri.EscapeDataString(id)}/rating", new RateBookRequest(rating), cancellationToken);
        return await BookAsync(response, cancellationToken);
    }

    public async Task<Book> SetOwnedAsync(string id, IReadOnlyList<BookFormat> owned, CancellationToken cancellationToken = default)
    {
        using var response = await http.PutAsJsonAsync($"api/books/{Uri.EscapeDataString(id)}/owned", new SetOwnedRequest(owned), cancellationToken);
        return await BookAsync(response, cancellationToken);
    }

    public async Task RemoveAsync(string id, CancellationToken cancellationToken = default)
    {
        using var response = await http.DeleteAsync($"api/books/{Uri.EscapeDataString(id)}", cancellationToken);
        await ThrowIfRefusedAsync(response);
    }

    public async Task<ImportBooksResult> ImportAsync(ImportBooksRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync("api/books/import", request, cancellationToken);
        await ThrowIfRefusedAsync(response, "Trove couldn't import that file.", aboutOneBook: false);
        return await response.Content.ReadFromJsonAsync<ImportBooksResult>(cancellationToken)
            ?? throw new InvalidOperationException("The server sent no import result.");
    }

    public async Task<BookGoal> GetGoalAsync(int year, CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<BookGoal>($"api/goals/books/{year}", cancellationToken)
        ?? throw new InvalidOperationException("The server sent no goal.");

    public async Task<BookGoal> SetGoalAsync(int year, int? target, CancellationToken cancellationToken = default)
    {
        using var response = await http.PutAsJsonAsync($"api/goals/books/{year}", new SetBookGoalRequest(target), cancellationToken);
        await ThrowIfRefusedAsync(response, "Trove couldn't save that goal.", aboutOneBook: false);
        return await response.Content.ReadFromJsonAsync<BookGoal>(cancellationToken)
            ?? throw new InvalidOperationException("The server sent no goal.");
    }

    private static async Task<Book> BookAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await ThrowIfRefusedAsync(response);
        return await response.Content.ReadFromJsonAsync<Book>(cancellationToken)
            ?? throw new InvalidOperationException("The server sent no book.");
    }

    /// <summary>
    /// Turns CORA's refusals into exceptions the pages say plainly. A 404 on one book's route means the book has gone; on
    /// the import or goal routes it means this CORA's Trove module is older than the app.
    /// </summary>
    private static async Task ThrowIfRefusedAsync(
        HttpResponseMessage response, string fallback = "Trove couldn't save that change.", bool aboutOneBook = true)
    {
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw aboutOneBook
                ? new KeyNotFoundException("That book isn't in Trove any more.")
                : new InvalidOperationException("This CORA's Trove module doesn't have books yet. Update the module, then try again.");
        }

        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            throw new InvalidOperationException(await ErrorAsync(response, fallback));
        }

        response.EnsureSuccessStatusCode();
    }

    private static async Task<string> ErrorAsync(HttpResponseMessage response, string fallback)
    {
        try
        {
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return CoraProblems.Detail(body.RootElement) ?? fallback;
        }
        catch (JsonException)
        {
            return fallback;
        }
    }
}
