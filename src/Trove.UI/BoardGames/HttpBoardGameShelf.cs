using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Trove.Core.BoardGames;

namespace Trove.UI.BoardGames;

/// <summary>The board game shelf through CORA's <c>/trove/api/board-games</c> routes.</summary>
public sealed class HttpBoardGameShelf(HttpClient http) : IBoardGameShelf
{
    private const string Root = "api/board-games";

    public async Task<BoardGameShelf> GetShelfAsync(CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<BoardGameShelf>(Root, cancellationToken)
        ?? throw new InvalidOperationException("The server sent no shelf.");

    public async Task<BoardGame> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync(Path(id), cancellationToken);
        await ThrowIfRefusedAsync(response);
        return await ReadGameAsync(response, cancellationToken);
    }

    public async Task<BoardGameLookup> LookUpAsync(string query, CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync($"{Root}/lookup?q={Uri.EscapeDataString(query)}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            throw new ArgumentException(await ErrorAsync(response, "Type at least 2 letters of the name."));
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<BoardGameLookup>(cancellationToken)
            ?? throw new InvalidOperationException("The server sent no matches.");
    }

    public async Task<AddBoardGameResult> AddAsync(AddBoardGameRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync(Root, request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            throw new ArgumentException(await ErrorAsync(response, "Trove couldn't add that game."));
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<AddBoardGameResult>(cancellationToken)
            ?? throw new InvalidOperationException("The server sent no game.");
    }

    public async Task<BoardGame> UpdateAsync(string id, UpdateBoardGameRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PutAsJsonAsync(Path(id), request, cancellationToken);
        await ThrowIfRefusedAsync(response, asArgument: true);
        return await ReadGameAsync(response, cancellationToken);
    }

    public async Task<BoardGame> MoveAsync(string id, MoveBoardGameRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync(Path(id) + "/move", request, cancellationToken);
        await ThrowIfRefusedAsync(response);
        return await ReadGameAsync(response, cancellationToken);
    }

    public async Task<BoardGame> RateAsync(string id, RateBoardGameRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PutAsJsonAsync(Path(id) + "/rating", request, cancellationToken);
        await ThrowIfRefusedAsync(response);
        return await ReadGameAsync(response, cancellationToken);
    }

    public async Task<BoardGame> LogPlayAsync(string id, LogPlayRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync(Path(id) + "/plays", request, cancellationToken);
        await ThrowIfRefusedAsync(response, asArgument: true);
        return await ReadGameAsync(response, cancellationToken);
    }

    public async Task<BoardGame> RemovePlayAsync(string id, string playId, CancellationToken cancellationToken = default)
    {
        using var response = await http.DeleteAsync($"{Path(id)}/plays/{Uri.EscapeDataString(playId)}", cancellationToken);
        await ThrowIfRefusedAsync(response, missing: "That game or that play isn't on the shelf any more.");
        return await ReadGameAsync(response, cancellationToken);
    }

    public async Task RemoveAsync(string id, CancellationToken cancellationToken = default)
    {
        using var response = await http.DeleteAsync(Path(id), cancellationToken);
        await ThrowIfRefusedAsync(response);
    }

    private static string Path(string id) => $"{Root}/{Uri.EscapeDataString(id)}";

    private static async Task<BoardGame> ReadGameAsync(HttpResponseMessage response, CancellationToken cancellationToken) =>
        await response.Content.ReadFromJsonAsync<BoardGame>(cancellationToken)
        ?? throw new InvalidOperationException("The server sent no game.");

    // asArgument: a 400 here means a detail the person typed, so the form can keep what they wrote and say why.
    private static async Task ThrowIfRefusedAsync(
        HttpResponseMessage response, bool asArgument = false, string missing = "That game isn't on the shelf any more.")
    {
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new KeyNotFoundException(missing);
        }

        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            var detail = await ErrorAsync(response, "Trove couldn't save that change.");
            throw asArgument ? new ArgumentException(detail) : new InvalidOperationException(detail);
        }

        response.EnsureSuccessStatusCode();
    }

    // The module answers a refusal with a problem whose detail is in plain words.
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
