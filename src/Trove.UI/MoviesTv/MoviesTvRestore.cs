using Trove.Core.MoviesTv;

namespace Trove.UI.MoviesTv;

/// <summary>
/// Undo after Remove: adds the movie or show again with its details and source, puts back details edited by hand over
/// the source's, then where it was, the day it was watched, its progress and its rating. Each step is handed to
/// <c>saved</c> as it lands, so a step that fails partway leaves the board showing what CORA has.
/// </summary>
public static class MoviesTvRestore
{
    public static async Task<Movie> PutBackAsync(IMoviesTvBoard board, Movie movie, DateOnly today, Action<Movie> saved)
    {
        var form = MovieDetailsForm.From(movie);
        var back = (await board.AddMovieAsync(form.ToAdd() with { WikidataId = movie.WikidataId, ImdbId = movie.ImdbId })).Movie;
        saved(back);
        // Details edited by hand go back over what the source gave when the movie was added again.
        if (MovieDetailsForm.From(back).ToUpdate() != form.ToUpdate())
        {
            back = await board.UpdateMovieAsync(back.Id, form.ToUpdate());
            saved(back);
        }

        if (back.State != movie.State || back.WatchedOn != movie.WatchedOn)
        {
            back = await board.MoveMovieAsync(back.Id, new MoveMovieRequest(movie.State, today, movie.WatchedOn));
            saved(back);
        }

        if (back.Rating != movie.Rating)
        {
            back = await board.RateMovieAsync(back.Id, new RateRequest(movie.Rating));
            saved(back);
        }

        return back;
    }

    /// <returns>The show as it came back, and whether its progress could be put back too. A show from TVmaze is read
    /// from TVmaze again; when TVmaze doesn't answer, it comes back typed, with no episodes to mark.</returns>
    public static async Task<(Show Show, bool ProgressKept)> PutBackAsync(IMoviesTvBoard board, Show show, DateOnly today, Action<Show> saved)
    {
        var form = ShowDetailsForm.From(show);
        var back = (await board.AddShowAsync(form.ToAdd() with { TvmazeId = show.TvmazeId })).Show;
        saved(back);
        // A show read from TVmaze again takes TVmaze's details; ones edited by hand go back over them.
        if (ShowDetailsForm.From(back).ToUpdate() != form.ToUpdate())
        {
            back = await board.UpdateShowAsync(back.Id, form.ToUpdate());
            saved(back);
        }

        var progressKept = true;
        if (show.WatchedThrough is { } through && back.WatchedThrough != through)
        {
            try
            {
                back = await board.SetProgressAsync(back.Id, new ProgressRequest(through.Season, through.Number, today));
                saved(back);
            }
            catch (InvalidOperationException)
            {
                // The episode isn't in the list it came back with; the rest still goes back.
                progressKept = false;
            }
        }

        if (back.State != show.State)
        {
            back = await board.MoveShowAsync(back.Id, new MoveShowRequest(show.State));
            saved(back);
        }

        if (back.Rating != show.Rating)
        {
            back = await board.RateShowAsync(back.Id, new RateRequest(show.Rating));
            saved(back);
        }

        return (back, progressKept);
    }

    /// <summary>
    /// Undo after a progress change: the old last episode (or none), then the column it was in, since watching can move
    /// a show to In progress or Done.
    /// </summary>
    public static async Task<Show> ProgressBackAsync(IMoviesTvBoard board, Show before, DateOnly today, Action<Show> saved)
    {
        var through = before.WatchedThrough;
        var back = await board.SetProgressAsync(before.Id, new ProgressRequest(through?.Season, through?.Number, today));
        saved(back);
        if (back.State != before.State)
        {
            back = await board.MoveShowAsync(before.Id, new MoveShowRequest(before.State));
            saved(back);
        }

        if (back.Rating != before.Rating)
        {
            back = await board.RateShowAsync(before.Id, new RateRequest(before.Rating));
            saved(back);
        }

        return back;
    }
}
