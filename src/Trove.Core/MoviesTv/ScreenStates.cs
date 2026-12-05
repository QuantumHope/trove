namespace Trove.Core.MoviesTv;

public static class ScreenStates
{
    /// <summary>The board's columns, in order. Skipped movies and shows are kept out of the way.</summary>
    public static IReadOnlyList<ScreenState> Columns { get; } = [ScreenState.Backlog, ScreenState.UpNext, ScreenState.InProgress, ScreenState.Done];

    public static IReadOnlyList<ScreenState> All { get; } = [.. Columns, ScreenState.Skipped];

    public static string Label(this ScreenState state) => state switch
    {
        ScreenState.Backlog => "Backlog",
        ScreenState.UpNext => "Up next",
        ScreenState.InProgress => "In progress",
        ScreenState.Done => "Done",
        ScreenState.Skipped => "Skipped",
        _ => state.ToString(),
    };

    /// <summary>
    /// One you'd like but don't own and haven't started: not owned, in the Backlog or Up next. One watched at a
    /// friend's or on a streaming service isn't on the wishlist just because you don't own it.
    /// </summary>
    public static bool OnWishlist(this Movie movie) => Wishlist(movie.Owned, movie.State);

    /// <inheritdoc cref="OnWishlist(Movie)"/>
    public static bool OnWishlist(this Show show) => Wishlist(show.Owned, show.State);

    private static bool Wishlist(bool owned, ScreenState state) => !owned && state is ScreenState.Backlog or ScreenState.UpNext;

    /// <summary>
    /// The menu's one-tap move for a movie, or null when there isn't one. In progress has none: the row's own Watched
    /// button is that step.
    /// </summary>
    public static (ScreenState To, string Label)? MovieForward(this ScreenState state) => state switch
    {
        ScreenState.Backlog => (ScreenState.UpNext, "Move to Up next"),
        ScreenState.UpNext => (ScreenState.InProgress, "Start watching"),
        ScreenState.Skipped => (ScreenState.Backlog, "Restore"),
        _ => null,
    };

    /// <summary>
    /// The menu's one-tap move for a show, or null when there isn't one. Watching an episode starts a show by itself,
    /// so Up next can still be started by hand for a show typed in with no episode list.
    /// </summary>
    public static (ScreenState To, string Label)? ShowForward(this ScreenState state) => state switch
    {
        ScreenState.Backlog => (ScreenState.UpNext, "Move to Up next"),
        ScreenState.UpNext => (ScreenState.InProgress, "Start watching"),
        ScreenState.InProgress => (ScreenState.Done, "Mark done"),
        ScreenState.Skipped => (ScreenState.Backlog, "Restore"),
        _ => null,
    };

    /// <summary>Whether a movie's row offers Watched: it's on the way, not done or skipped.</summary>
    public static bool CanMarkWatched(this Movie movie) =>
        movie.State is ScreenState.Backlog or ScreenState.UpNext or ScreenState.InProgress;
}
