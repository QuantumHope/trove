using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Trove.Core.MoviesTv;

namespace Trove.UI.MoviesTv;

/// <summary>
/// The movies and TV board through CORA's <c>/trove/api/movies-tv</c>, <c>/trove/api/movies</c> and
/// <c>/trove/api/shows</c> routes.
/// </summary>
public sealed class HttpMoviesTvBoard(HttpClient http) : IMoviesTvBoard
{
    private const string Movies = "api/movies";
    private const string Shows = "api/shows";
    private const string MissingMovie = "That movie isn't on the board any more.";
    private const string MissingShow = "That show isn't on the board any more.";

    public async Task<MoviesTvBoard> GetBoardAsync(CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<MoviesTvBoard>("api/movies-tv", cancellationToken)
        ?? throw new InvalidOperationException("The server sent no board.");

    public async Task<Movie> GetMovieAsync(string id, CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync(MoviePath(id), cancellationToken);
        await ThrowIfRefusedAsync(response, MissingMovie);
        return await ReadAsync<Movie>(response, cancellationToken);
    }

    public Task<MovieLookup> LookUpMoviesAsync(string query, CancellationToken cancellationToken = default) =>
        LookUpAsync<MovieLookup>(Movies, query, cancellationToken);

    public Task<AddMovieResult> AddMovieAsync(AddMovieRequest request, CancellationToken cancellationToken = default) =>
        AddAsync<AddMovieRequest, AddMovieResult>(Movies, request, "Trove couldn't add that movie.", cancellationToken);

    public async Task<Movie> UpdateMovieAsync(string id, UpdateMovieRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PutAsJsonAsync(MoviePath(id), request, cancellationToken);
        await ThrowIfRefusedAsync(response, MissingMovie, asArgument: true);
        return await ReadAsync<Movie>(response, cancellationToken);
    }

    public async Task<Movie> MoveMovieAsync(string id, MoveMovieRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync(MoviePath(id) + "/move", request, cancellationToken);
        await ThrowIfRefusedAsync(response, MissingMovie);
        return await ReadAsync<Movie>(response, cancellationToken);
    }

    public async Task<Movie> RateMovieAsync(string id, RateRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PutAsJsonAsync(MoviePath(id) + "/rating", request, cancellationToken);
        await ThrowIfRefusedAsync(response, MissingMovie);
        return await ReadAsync<Movie>(response, cancellationToken);
    }

    public async Task RemoveMovieAsync(string id, CancellationToken cancellationToken = default)
    {
        using var response = await http.DeleteAsync(MoviePath(id), cancellationToken);
        await ThrowIfRefusedAsync(response, MissingMovie);
    }

    public async Task<ShowDetail> GetShowAsync(string id, CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync(ShowPath(id), cancellationToken);
        await ThrowIfRefusedAsync(response, MissingShow);
        return await ReadAsync<ShowDetail>(response, cancellationToken);
    }

    public Task<ShowLookup> LookUpShowsAsync(string query, CancellationToken cancellationToken = default) =>
        LookUpAsync<ShowLookup>(Shows, query, cancellationToken);

    public Task<AddShowResult> AddShowAsync(AddShowRequest request, CancellationToken cancellationToken = default) =>
        AddAsync<AddShowRequest, AddShowResult>(Shows, request, "Trove couldn't add that show.", cancellationToken);

    public async Task<Show> UpdateShowAsync(string id, UpdateShowRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PutAsJsonAsync(ShowPath(id), request, cancellationToken);
        await ThrowIfRefusedAsync(response, MissingShow, asArgument: true);
        return await ReadAsync<Show>(response, cancellationToken);
    }

    public async Task<Show> MoveShowAsync(string id, MoveShowRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync(ShowPath(id) + "/move", request, cancellationToken);
        await ThrowIfRefusedAsync(response, MissingShow);
        return await ReadAsync<Show>(response, cancellationToken);
    }

    public async Task<Show> RateShowAsync(string id, RateRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PutAsJsonAsync(ShowPath(id) + "/rating", request, cancellationToken);
        await ThrowIfRefusedAsync(response, MissingShow);
        return await ReadAsync<Show>(response, cancellationToken);
    }

    public async Task<Show> SetProgressAsync(string id, ProgressRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PutAsJsonAsync(ShowPath(id) + "/progress", request, cancellationToken);
        await ThrowIfRefusedAsync(response, MissingShow);
        return await ReadAsync<Show>(response, cancellationToken);
    }

    public async Task<ShowDetail> RefreshShowAsync(string id, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsync(ShowPath(id) + "/refresh", content: null, cancellationToken);
        await ThrowIfRefusedAsync(response, MissingShow);
        return await ReadAsync<ShowDetail>(response, cancellationToken);
    }

    public async Task RemoveShowAsync(string id, CancellationToken cancellationToken = default)
    {
        using var response = await http.DeleteAsync(ShowPath(id), cancellationToken);
        await ThrowIfRefusedAsync(response, MissingShow);
    }

    private static string MoviePath(string id) => $"{Movies}/{Uri.EscapeDataString(id)}";

    private static string ShowPath(string id) => $"{Shows}/{Uri.EscapeDataString(id)}";

    private async Task<T> LookUpAsync<T>(string root, string query, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync($"{root}/lookup?q={Uri.EscapeDataString(query)}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            throw new ArgumentException(await ErrorAsync(response, "Type at least 2 letters of the title."));
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken)
            ?? throw new InvalidOperationException("The server sent no matches.");
    }

    private async Task<TResult> AddAsync<TRequest, TResult>(string root, TRequest request, string refused, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync(root, request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            throw new ArgumentException(await ErrorAsync(response, refused));
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<TResult>(cancellationToken)
            ?? throw new InvalidOperationException("The server sent nothing back.");
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken) =>
        await response.Content.ReadFromJsonAsync<T>(cancellationToken)
        ?? throw new InvalidOperationException("The server sent nothing back.");

    // asArgument: a 400 here means a detail the person typed, so the form can keep what they wrote and say why.
    private static async Task ThrowIfRefusedAsync(HttpResponseMessage response, string missing, bool asArgument = false)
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
