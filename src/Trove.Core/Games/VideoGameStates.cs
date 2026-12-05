using System.Globalization;

namespace Trove.Core.Games;

/// <summary>The board's rules for video games: its columns, their words, the one-tap move and what can be rated.</summary>
public static class VideoGameStates
{
    /// <summary>The board's columns, in order. Skipped games are kept out of the way.</summary>
    public static IReadOnlyList<VideoGameState> Columns { get; } =
        [VideoGameState.Backlog, VideoGameState.UpNext, VideoGameState.InProgress, VideoGameState.Done];

    public static IReadOnlyList<VideoGameState> All { get; } = [.. Columns, VideoGameState.Skipped];

    public static string Label(this VideoGameState state) => state switch
    {
        VideoGameState.Backlog => "Backlog",
        VideoGameState.UpNext => "Up next",
        VideoGameState.InProgress => "In progress",
        VideoGameState.Done => "Done",
        VideoGameState.Skipped => "Skipped",
        _ => state.ToString(),
    };

    /// <summary>The card's one-tap move: the next step along, or null when it's finished.</summary>
    public static (VideoGameState To, string Label)? Forward(this VideoGameState state) => state switch
    {
        VideoGameState.Backlog => (VideoGameState.UpNext, "Move to Up next"),
        VideoGameState.UpNext => (VideoGameState.InProgress, "Start"),
        VideoGameState.InProgress => (VideoGameState.Done, "Mark done"),
        VideoGameState.Skipped => (VideoGameState.Backlog, "Restore"),
        _ => null,
    };

    /// <summary>A rating belongs to a game you've played: In progress or Done, as with the other kinds.</summary>
    public static bool CanRate(this VideoGameState? state) => state is VideoGameState.InProgress or VideoGameState.Done;

    /// <summary>A game you'd like but don't own and haven't started. Steam games are always owned.</summary>
    public static bool OnWishlist(this VideoGame game) =>
        !game.Owned && game.State is VideoGameState.Backlog or VideoGameState.UpNext;

    /// <summary>
    /// Hours played the way a card says them: "Not played yet", "45 min played", "12.5 h played", "1,204 h played".
    /// One decimal under 100 hours (a trailing .0 dropped), whole hours from there.
    /// </summary>
    public static string Playtime(int minutes)
    {
        if (minutes <= 0)
        {
            return "Not played yet";
        }

        if (minutes < 60)
        {
            return $"{minutes} min played";
        }

        var hours = minutes / 60m;
        var shown = hours < 100 ? Math.Round(hours, 1, MidpointRounding.AwayFromZero) : Math.Round(hours, 0, MidpointRounding.AwayFromZero);
        return $"{shown.ToString(shown < 100 ? "0.#" : "#,0", CultureInfo.InvariantCulture)} h played";
    }
}
