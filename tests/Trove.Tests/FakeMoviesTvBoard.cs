using Trove.Core.MoviesTv;

namespace Trove.Tests;

/// <summary>
/// The movies and TV board in memory, keeping the module's rules: watching an episode starts a show and the last
/// episode of an ended show finishes it; moving a movie into Done records the day.
/// </summary>
internal sealed class FakeMoviesTvBoard : IMoviesTvBoard
{
    private static readonly DateTimeOffset Added = DateTimeOffset.Parse("2026-11-20T12:00:00Z");
    private readonly List<Movie> movies =
    [
        new("arrival", "Arrival", 2016, "Denis Villeneuve", 116, null, "Q20501", "tt2543164", true, ScreenState.UpNext, null, null, Added),
        new("dune2", "Dune: Part Two", 2024, "Denis Villeneuve", 166, null, "Q104814545", null, false, ScreenState.Backlog, null, null, Added),
        new("matrix", "The Matrix", 1999, "Lana Wachowski, Lilly Wachowski", 136, null, "Q83495", "tt0133093", true, ScreenState.Done, 4.5m,
            new DateOnly(2026, 11, 20), Added),
    ];

    private readonly List<Show> shows = [];
    private readonly Dictionary<string, List<Episode>> episodes = [];
    private int next;

    public FakeMoviesTvBoard()
    {
        AddShow(new Show("severance", "Severance", 2022, "Apple TV+", "Running", null, 44933, "https://www.tvmaze.com/shows/44933/severance", false,
                ScreenState.InProgress, null, new EpisodeRef(1, 9), null, 0, 0, Added, Added),
            [.. Season(1, 9, new DateOnly(2022, 2, 18)), .. Season(2, 10, new DateOnly(2025, 1, 17))]);
        AddShow(new Show("fleabag", "Fleabag", 2016, "BBC Three", "Ended", null, 3765, "https://www.tvmaze.com/shows/3765/fleabag", true,
                ScreenState.InProgress, null, new EpisodeRef(2, 5), null, 0, 0, Added, Added),
            [.. Season(1, 6, new DateOnly(2016, 7, 21)), .. Season(2, 6, new DateOnly(2019, 3, 4))]);
        AddShow(new Show("local", "Local News Hour", null, null, null, null, null, null, true, ScreenState.Backlog, null, null, null, 0, 0, Added, null), []);
    }

    public List<string> MovieLookups { get; } = [];
    public List<string> ShowLookups { get; } = [];
    public List<AddMovieRequest> MovieAdds { get; } = [];
    public List<AddShowRequest> ShowAdds { get; } = [];
    public List<(string Id, MoveMovieRequest Request)> MovieMoves { get; } = [];
    public List<(string Id, ScreenState State)> ShowMoves { get; } = [];
    public List<(string Id, decimal? Rating)> Ratings { get; } = [];
    public List<(string Id, ProgressRequest Request)> Progress { get; } = [];
    public List<(string Id, UpdateMovieRequest Request)> MovieUpdates { get; } = [];
    public List<(string Id, UpdateShowRequest Request)> ShowUpdates { get; } = [];
    public List<string> Refreshes { get; } = [];
    public List<string> Removed { get; } = [];
    public string? LookupError { get; set; }
    public string? LoadFailure { get; set; }

    /// <summary>Episodes TVmaze has that the board doesn't yet; the next refresh adds them.</summary>
    public List<(string ShowId, Episode Episode)> Upcoming { get; } = [];

    public void Clear()
    {
        movies.Clear();
        shows.Clear();
    }

    public Show ShowById(string id) => FindShow(id);

    public Movie MovieById(string id) => FindMovie(id);

    public Task<MoviesTvBoard> GetBoardAsync(CancellationToken cancellationToken = default) =>
        LoadFailure is { } failure
            ? Task.FromException<MoviesTvBoard>(new HttpRequestException(failure))
            : Task.FromResult(new MoviesTvBoard([.. movies], [.. shows]));

    public Task<Movie> GetMovieAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult(FindMovie(id));

    /// <summary>When set, the next movie search waits for this answer, as a slow Wikidata would.</summary>
    public TaskCompletionSource<MovieLookup>? PendingMovieLookup { get; set; }

    public Task<MovieLookup> LookUpMoviesAsync(string query, CancellationToken cancellationToken = default)
    {
        MovieLookups.Add(query);
        if (PendingMovieLookup is { } pending)
        {
            PendingMovieLookup = null;
            return pending.Task;
        }

        if (LookupError is not null)
        {
            return Task.FromResult(new MovieLookup([], LookupError));
        }

        return Task.FromResult(query == "Heat"
            ? new MovieLookup([new MovieMatch("Q1140317", "Heat", "1995 film by Michael Mann", 1995, "Michael Mann", 170, null, "tt0113277", "https://www.wikidata.org/wiki/Q1140317")])
            : new MovieLookup([]));
    }

    public Task<AddMovieResult> AddMovieAsync(AddMovieRequest request, CancellationToken cancellationToken = default)
    {
        MovieAdds.Add(request);
        if (movies.FirstOrDefault(m => string.Equals(m.Title, request.Title, StringComparison.OrdinalIgnoreCase)) is { } existing)
        {
            return Task.FromResult(new AddMovieResult(existing, AlreadyAdded: true));
        }

        var movie = new Movie($"m{++next}", request.Title!, request.Year, request.Directors, request.RuntimeMinutes, request.ImageUrl,
            request.WikidataId, request.ImdbId, request.Owned, ScreenState.Backlog, null, null, DateTimeOffset.UtcNow);
        movies.Add(movie);
        return Task.FromResult(new AddMovieResult(movie, AlreadyAdded: false));
    }

    public Task<Movie> UpdateMovieAsync(string id, UpdateMovieRequest request, CancellationToken cancellationToken = default)
    {
        MovieUpdates.Add((id, request));
        return Task.FromResult(Replace(FindMovie(id) with
        {
            Title = request.Title!, Year = request.Year, Directors = request.Directors, RuntimeMinutes = request.RuntimeMinutes,
            ImageUrl = request.ImageUrl, Owned = request.Owned,
        }));
    }

    public Task<Movie> MoveMovieAsync(string id, MoveMovieRequest request, CancellationToken cancellationToken = default)
    {
        MovieMoves.Add((id, request));
        var movie = FindMovie(id);
        var watched = request.State == ScreenState.Done ? request.WatchedOn ?? request.Today ?? DateOnly.FromDateTime(DateTime.Today) : (DateOnly?)null;
        return Task.FromResult(Replace(movie with { State = request.State, WatchedOn = watched }));
    }

    public Task<Movie> RateMovieAsync(string id, RateRequest request, CancellationToken cancellationToken = default)
    {
        Ratings.Add((id, request.Rating));
        return Task.FromResult(Replace(FindMovie(id) with { Rating = request.Rating }));
    }

    public Task RemoveMovieAsync(string id, CancellationToken cancellationToken = default)
    {
        Removed.Add(id);
        movies.RemoveAll(m => m.Id == id);
        return Task.CompletedTask;
    }

    public Task<ShowDetail> GetShowAsync(string id, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ShowDetail(FindShow(id), [.. episodes[id]]));

    public Task<ShowLookup> LookUpShowsAsync(string query, CancellationToken cancellationToken = default)
    {
        ShowLookups.Add(query);
        if (LookupError is not null)
        {
            return Task.FromResult(new ShowLookup([], LookupError));
        }

        return Task.FromResult(query == "Slow Horses"
            ? new ShowLookup([new ShowMatch(51617, "Slow Horses", 2022, "Apple TV+", "Running", null,
                "A team of British intelligence agents who serve in a dumping ground department of MI5.", "https://www.tvmaze.com/shows/51617/slow-horses")])
            : new ShowLookup([]));
    }

    public Task<AddShowResult> AddShowAsync(AddShowRequest request, CancellationToken cancellationToken = default)
    {
        ShowAdds.Add(request);
        if (shows.FirstOrDefault(s => (request.TvmazeId is not null && s.TvmazeId == request.TvmazeId)
                || string.Equals(s.Title, request.Title, StringComparison.OrdinalIgnoreCase)) is { } existing)
        {
            return Task.FromResult(new AddShowResult(existing, AlreadyAdded: true));
        }

        var id = $"s{++next}";
        // A show from TVmaze comes with its episodes; the fake gives Severance's back to a re-added Severance.
        List<Episode> list = request.TvmazeId == 44933 ? [.. Season(1, 9, new DateOnly(2022, 2, 18)), .. Season(2, 10, new DateOnly(2025, 1, 17))]
            : request.TvmazeId is not null ? [.. Season(1, 6, new DateOnly(2022, 3, 1))]
            : [];
        // As in the module, TVmaze's details win over the ones sent when the show is read from TVmaze.
        var (title, network) = request.TvmazeId == 44933 ? ("Severance", "Apple TV+") : (request.Title!, request.Network);
        var show = new Show(id, title, request.Year, network, request.TvmazeId is null ? null : "Running", request.ImageUrl,
            request.TvmazeId, request.TvmazeId is { } t ? $"https://www.tvmaze.com/shows/{t}" : null, request.Owned, ScreenState.Backlog, null, null, null, 0, 0,
            DateTimeOffset.UtcNow, request.TvmazeId is null ? null : DateTimeOffset.UtcNow);
        AddShow(show, list);
        return Task.FromResult(new AddShowResult(FindShow(id), AlreadyAdded: false));
    }

    public Task<Show> UpdateShowAsync(string id, UpdateShowRequest request, CancellationToken cancellationToken = default)
    {
        ShowUpdates.Add((id, request));
        return Task.FromResult(Replace(FindShow(id) with
        {
            Title = request.Title!, Year = request.Year, Network = request.Network, ImageUrl = request.ImageUrl, Owned = request.Owned,
        }));
    }

    public Task<Show> MoveShowAsync(string id, MoveShowRequest request, CancellationToken cancellationToken = default)
    {
        ShowMoves.Add((id, request.State));
        return Task.FromResult(Replace(FindShow(id) with { State = request.State }));
    }

    public Task<Show> RateShowAsync(string id, RateRequest request, CancellationToken cancellationToken = default)
    {
        Ratings.Add((id, request.Rating));
        return Task.FromResult(Replace(FindShow(id) with { Rating = request.Rating }));
    }

    public Task<Show> SetProgressAsync(string id, ProgressRequest request, CancellationToken cancellationToken = default)
    {
        Progress.Add((id, request));
        var show = FindShow(id);
        var list = episodes[id];
        if (request.Season is null && request.Number is null)
        {
            return Task.FromResult(Replace(Counted(show with { WatchedThrough = null }, list)));
        }

        if (!list.Any(e => e.Season == request.Season && e.Number == request.Number))
        {
            throw new InvalidOperationException("That episode isn't in the show's list.");
        }

        var through = new EpisodeRef(request.Season!.Value, request.Number!.Value);
        var state = show.State is ScreenState.Backlog or ScreenState.UpNext or ScreenState.Skipped ? ScreenState.InProgress : show.State;
        if (list[^1].Season == through.Season && list[^1].Number == through.Number && show.Status == "Ended")
        {
            state = ScreenState.Done;
        }

        return Task.FromResult(Replace(Counted(show with { WatchedThrough = through, State = state }, list)));
    }

    public Task<ShowDetail> RefreshShowAsync(string id, CancellationToken cancellationToken = default)
    {
        Refreshes.Add(id);
        var show = FindShow(id);
        if (show.TvmazeId is null)
        {
            throw new InvalidOperationException("This show wasn't looked up on TVmaze.");
        }

        var list = episodes[id];
        foreach (var (_, episode) in Upcoming.Where(u => u.ShowId == id))
        {
            list.Add(episode);
        }

        Upcoming.RemoveAll(u => u.ShowId == id);
        var fresh = Replace(Counted(show with { EpisodesCheckedAt = DateTimeOffset.UtcNow }, list));
        return Task.FromResult(new ShowDetail(fresh, [.. list]));
    }

    public Task RemoveShowAsync(string id, CancellationToken cancellationToken = default)
    {
        Removed.Add(id);
        shows.RemoveAll(s => s.Id == id);
        return Task.CompletedTask;
    }

    private void AddShow(Show show, List<Episode> list)
    {
        episodes[show.Id] = list;
        shows.Add(Counted(show, list));
    }

    private static IEnumerable<Episode> Season(int season, int count, DateOnly first) =>
        Enumerable.Range(1, count).Select(n => new Episode(season, n, $"Episode {season}.{n}", first.AddDays(7 * (n - 1)), 50));

    // NextEpisode and the counts, worked out from the list as the module does.
    private static Show Counted(Show show, List<Episode> list)
    {
        var watched = list.Count(e => e.IsWatched(show.WatchedThrough));
        var nextEpisode = list.FirstOrDefault(e => !e.IsWatched(show.WatchedThrough));
        return show with { NextEpisode = nextEpisode, EpisodeCount = list.Count, WatchedCount = watched };
    }

    private Movie FindMovie(string id) => movies.FirstOrDefault(m => m.Id == id) ?? throw new KeyNotFoundException("That movie isn't on the board any more.");

    private Show FindShow(string id) => shows.FirstOrDefault(s => s.Id == id) ?? throw new KeyNotFoundException("That show isn't on the board any more.");

    private Movie Replace(Movie movie)
    {
        movies[movies.FindIndex(m => m.Id == movie.Id)] = movie;
        return movie;
    }

    private Show Replace(Show show)
    {
        shows[shows.FindIndex(s => s.Id == show.Id)] = show;
        return show;
    }
}
