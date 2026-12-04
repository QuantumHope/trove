namespace Trove.Core.MoviesTv;

/// <summary>The movies and TV board's data, kept by CORA's Trove module.</summary>
public interface IMoviesTvBoard
{
    Task<MoviesTvBoard> GetBoardAsync(CancellationToken cancellationToken = default);

    // Movies

    /// <exception cref="KeyNotFoundException">No such movie.</exception>
    Task<Movie> GetMovieAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Movies on Wikidata whose title matches. Wikidata being out of reach is an answer, not an error.</summary>
    /// <exception cref="ArgumentException">The search is too short or too long; the message says which.</exception>
    Task<MovieLookup> LookUpMoviesAsync(string query, CancellationToken cancellationToken = default);

    /// <exception cref="ArgumentException">A detail is missing or out of range; the message says which.</exception>
    Task<AddMovieResult> AddMovieAsync(AddMovieRequest request, CancellationToken cancellationToken = default);

    /// <exception cref="KeyNotFoundException">No such movie.</exception>
    /// <exception cref="ArgumentException">A detail is missing or out of range.</exception>
    Task<Movie> UpdateMovieAsync(string id, UpdateMovieRequest request, CancellationToken cancellationToken = default);

    /// <summary>Moving into Done records the day watched; moving out of Done clears it.</summary>
    /// <exception cref="KeyNotFoundException">No such movie.</exception>
    Task<Movie> MoveMovieAsync(string id, MoveMovieRequest request, CancellationToken cancellationToken = default);

    /// <exception cref="KeyNotFoundException">No such movie.</exception>
    Task<Movie> RateMovieAsync(string id, RateRequest request, CancellationToken cancellationToken = default);

    /// <exception cref="KeyNotFoundException">No such movie.</exception>
    Task RemoveMovieAsync(string id, CancellationToken cancellationToken = default);

    // Shows

    /// <summary>The show and its episodes. The module checks TVmaze first when the list is a few days old.</summary>
    /// <exception cref="KeyNotFoundException">No such show.</exception>
    Task<ShowDetail> GetShowAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Shows on TVmaze whose name matches. TVmaze being out of reach is an answer, not an error.</summary>
    /// <exception cref="ArgumentException">The search is too short or too long; the message says which.</exception>
    Task<ShowLookup> LookUpShowsAsync(string query, CancellationToken cancellationToken = default);

    /// <exception cref="ArgumentException">A detail is missing or out of range; the message says which.</exception>
    Task<AddShowResult> AddShowAsync(AddShowRequest request, CancellationToken cancellationToken = default);

    /// <exception cref="KeyNotFoundException">No such show.</exception>
    /// <exception cref="ArgumentException">A detail is missing or out of range.</exception>
    Task<Show> UpdateShowAsync(string id, UpdateShowRequest request, CancellationToken cancellationToken = default);

    /// <exception cref="KeyNotFoundException">No such show.</exception>
    Task<Show> MoveShowAsync(string id, MoveShowRequest request, CancellationToken cancellationToken = default);

    /// <exception cref="KeyNotFoundException">No such show.</exception>
    Task<Show> RateShowAsync(string id, RateRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets the last episode watched, or clears it. Watching starts a show that hadn't been (Backlog, Up next or
    /// Skipped go to In progress), and the last episode of a show that has ended moves it to Done.
    /// </summary>
    /// <exception cref="KeyNotFoundException">No such show.</exception>
    /// <exception cref="InvalidOperationException">The episode isn't in the show's list.</exception>
    Task<Show> SetProgressAsync(string id, ProgressRequest request, CancellationToken cancellationToken = default);

    /// <summary>Reads the show and its episodes from TVmaze again, keeping what's watched.</summary>
    /// <exception cref="KeyNotFoundException">No such show.</exception>
    /// <exception cref="InvalidOperationException">The show was typed in, or TVmaze didn't answer.</exception>
    Task<ShowDetail> RefreshShowAsync(string id, CancellationToken cancellationToken = default);

    /// <exception cref="KeyNotFoundException">No such show.</exception>
    Task RemoveShowAsync(string id, CancellationToken cancellationToken = default);
}
