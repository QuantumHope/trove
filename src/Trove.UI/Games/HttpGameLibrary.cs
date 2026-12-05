using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Trove.Core.Games;

namespace Trove.UI.Games;

/// <summary>Video games and Steam through CORA's <c>/trove/api/games</c> and <c>/trove/api/steam</c> routes.</summary>
public sealed class HttpGameLibrary(HttpClient http) : IGameLibrary
{
    private const string Root = "api/games";
    private const string Steam = "api/steam";

    public async Task<GameBoard> GetBoardAsync(CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync(Root, cancellationToken);
        await ThrowIfRefusedAsync(response, aboutOneGame: false);
        return await ReadAsync<GameBoard>(response, "board", cancellationToken);
    }

    public async Task<SteamShelf> GetSteamShelfAsync(CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync(Root + "/steam", cancellationToken);
        await ThrowIfRefusedAsync(response, aboutOneGame: false);
        return await ReadAsync<SteamShelf>(response, "Steam shelf", cancellationToken);
    }

    public async Task<AddVideoGameResult> AddAsync(AddVideoGameRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync(Root, request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            throw new ArgumentException(await ErrorAsync(response, "Trove couldn't add that game."));
        }

        await ThrowIfRefusedAsync(response, aboutOneGame: false);
        return await ReadAsync<AddVideoGameResult>(response, "game", cancellationToken);
    }

    public async Task<VideoGame> MoveAsync(string id, MoveVideoGameRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync(Path(id) + "/move", request, cancellationToken);
        await ThrowIfRefusedAsync(response);
        return await ReadAsync<VideoGame>(response, "game", cancellationToken);
    }

    public async Task<VideoGame> RateAsync(string id, RateVideoGameRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PutAsJsonAsync(Path(id) + "/rating", request, cancellationToken);
        await ThrowIfRefusedAsync(response);
        return await ReadAsync<VideoGame>(response, "game", cancellationToken);
    }

    public async Task RemoveAsync(string id, CancellationToken cancellationToken = default)
    {
        using var response = await http.DeleteAsync(Path(id), cancellationToken);
        await ThrowIfRefusedAsync(response);
    }

    public async Task<SteamStatus> GetSteamAsync(CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync(Steam, cancellationToken);
        await ThrowIfRefusedAsync(response, aboutOneGame: false);
        return await ReadAsync<SteamStatus>(response, "Steam status", cancellationToken);
    }

    public async Task<ConnectSteamResult> ConnectSteamAsync(ConnectSteamRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PutAsJsonAsync(Steam, request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            // A profile Steam won't read comes back as a result with its reason; anything else as a problem.
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            try
            {
                if (JsonSerializer.Deserialize<ConnectSteamResult>(body, JsonSerializerOptions.Web) is { Steam: not null } refused)
                {
                    return refused;
                }
            }
            catch (JsonException)
            {
            }

            throw new ArgumentException(Detail(body) ?? "Steam didn't take that profile.");
        }

        await ThrowIfRefusedAsync(response, aboutOneGame: false);
        return await ReadAsync<ConnectSteamResult>(response, "answer", cancellationToken);
    }

    public async Task<SteamStatus> SetPreferencesAsync(SteamPreferencesRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PutAsJsonAsync(Steam + "/preferences", request, cancellationToken);
        await ThrowIfRefusedAsync(response, aboutOneGame: false);
        return await ReadAsync<SteamStatus>(response, "Steam status", cancellationToken);
    }

    public async Task DisconnectSteamAsync(CancellationToken cancellationToken = default)
    {
        using var response = await http.DeleteAsync(Steam, cancellationToken);
        await ThrowIfRefusedAsync(response, aboutOneGame: false);
    }

    public async Task<SyncSteamResult> SyncSteamAsync(CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsync(Steam + "/sync", content: null, cancellationToken);
        await ThrowIfRefusedAsync(response, aboutOneGame: false);
        return await ReadAsync<SyncSteamResult>(response, "sync result", cancellationToken);
    }

    private static string Path(string id) => $"{Root}/{Uri.EscapeDataString(id)}";

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, string what, CancellationToken cancellationToken) =>
        await response.Content.ReadFromJsonAsync<T>(cancellationToken)
        ?? throw new InvalidOperationException($"The server sent no {what}.");

    /// <summary>
    /// CORA's refusals as exceptions the pages say plainly. A 404 on one game's route means the game has gone; on the
    /// board or Steam routes it means this CORA's Trove module is older than the app.
    /// </summary>
    private static async Task ThrowIfRefusedAsync(HttpResponseMessage response, bool aboutOneGame = true)
    {
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw aboutOneGame
                ? new KeyNotFoundException("That game isn't in Trove any more.")
                : new InvalidOperationException("This CORA's Trove module doesn't have games yet. Update the module, then try again.");
        }

        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict)
        {
            throw new InvalidOperationException(await ErrorAsync(response, "Trove couldn't save that change."));
        }

        response.EnsureSuccessStatusCode();
    }

    private static async Task<string> ErrorAsync(HttpResponseMessage response, string fallback) =>
        Detail(await response.Content.ReadAsStringAsync()) ?? fallback;

    private static string? Detail(string body)
    {
        try
        {
            using var problem = JsonDocument.Parse(body);
            return CoraProblems.Detail(problem.RootElement);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
