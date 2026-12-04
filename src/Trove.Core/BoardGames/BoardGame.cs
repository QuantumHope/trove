using System.Text.Json.Serialization;

namespace Trove.Core.BoardGames;

/// <summary>
/// Where a board game sits on the shelf: the same five words as every other kind. Backlog holds every game not
/// started yet, owned or wished for; <see cref="BoardGame.Owned"/> tells the two apart. The wire shapes in this file match
/// CORA's Trove module (<c>CORA.Trove.BoardGames</c>) field for field: the app and the module live in different
/// repositories, so the JSON is the contract (ADR-126).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<GameState>))]
public enum GameState
{
    Backlog,
    UpNext,
    InProgress,
    Done,
    Skipped,
}

public static class GameStates
{
    /// <summary>The board's columns, in order. Skipped games are kept out of the way.</summary>
    public static IReadOnlyList<GameState> Columns { get; } = [GameState.Backlog, GameState.UpNext, GameState.InProgress, GameState.Done];

    public static IReadOnlyList<GameState> All { get; } = [.. Columns, GameState.Skipped];

    public static string Label(this GameState state) => state switch
    {
        GameState.Backlog => "Backlog",
        GameState.UpNext => "Up next",
        GameState.InProgress => "In progress",
        GameState.Done => "Done",
        GameState.Skipped => "Skipped",
        _ => state.ToString(),
    };

    /// <summary>
    /// A game you'd like but don't own and haven't started: not owned, in the Backlog or Up next. A game played at a
    /// friend's, or one you'd finished with, isn't on the wishlist just because you don't own it.
    /// </summary>
    public static bool OnWishlist(this BoardGame game) =>
        !game.Owned && game.State is GameState.Backlog or GameState.UpNext;

    /// <summary>
    /// The menu's one-tap move, or null when there isn't one. Up next has none: logging a play is how a game starts,
    /// and the row has its own button for that.
    /// </summary>
    public static (GameState To, string Label)? Forward(this GameState state) => state switch
    {
        GameState.Backlog => (GameState.UpNext, "Move to Up next"),
        GameState.InProgress => (GameState.Done, "Mark done"),
        GameState.Skipped => (GameState.Backlog, "Restore"),
        _ => null,
    };
}

/// <summary>One time a game was played.</summary>
/// <param name="Players">Who played, as typed: names, a count, or both.</param>
public sealed record Play(string Id, DateOnly PlayedOn, string? Players, string? Note);

/// <summary>A board game on the shelf.</summary>
/// <param name="Year">The year it was published. Negative for a year BCE.</param>
/// <param name="PlayMinutes">How long a game takes, in minutes.</param>
/// <param name="Designers">Who designed it, as one line.</param>
/// <param name="ImageUrl">A picture: Wikimedia Commons for a game found on Wikidata, or a link typed in.</param>
/// <param name="WikidataId">The Wikidata item the details came from; null for a game typed in.</param>
/// <param name="Owned">Whether a copy is in the collection, separate from the state.</param>
/// <param name="Plays">Every play logged, most recent first.</param>
public sealed record BoardGame(
    string Id,
    string Name,
    int? Year,
    int? MinPlayers,
    int? MaxPlayers,
    int? PlayMinutes,
    string? Designers,
    string? ImageUrl,
    string? WikidataId,
    bool Owned,
    GameState State,
    decimal? Rating,
    DateTimeOffset AddedAt,
    IReadOnlyList<Play> Plays)
{
    public string? WikidataUrl => WikidataId is null ? null : "https://www.wikidata.org/wiki/" + WikidataId;
}

public sealed record BoardGameShelf(IReadOnlyList<BoardGame> Games);

/// <summary>A game to put on the shelf. Only the name is needed; a pick from the lookup carries its Wikidata id.</summary>
public sealed record AddBoardGameRequest(
    string? Name,
    int? Year = null,
    int? MinPlayers = null,
    int? MaxPlayers = null,
    int? PlayMinutes = null,
    string? Designers = null,
    string? ImageUrl = null,
    bool Owned = false,
    string? WikidataId = null);

/// <param name="AlreadyAdded">The game was on the shelf already; a skipped one moves back to the Backlog.</param>
public sealed record AddBoardGameResult(BoardGame Game, bool AlreadyAdded);

/// <summary>A game's details, as edited. Every field is replaced; the Wikidata item it came from is kept.</summary>
public sealed record UpdateBoardGameRequest(
    string? Name,
    int? Year,
    int? MinPlayers,
    int? MaxPlayers,
    int? PlayMinutes,
    string? Designers,
    string? ImageUrl,
    bool Owned);

public sealed record MoveBoardGameRequest(GameState State);

public sealed record RateBoardGameRequest(decimal? Rating);

/// <summary>A play to log. The day defaults to <paramref name="Today"/>, the person's own date.</summary>
public sealed record LogPlayRequest(DateOnly? PlayedOn = null, string? Players = null, string? Note = null, DateOnly? Today = null);

/// <summary>A game Wikidata knows, offered while adding one.</summary>
public sealed record BoardGameMatch(
    string WikidataId,
    string Name,
    string? Description,
    int? Year,
    int? MinPlayers,
    int? MaxPlayers,
    int? PlayMinutes,
    string? Designers,
    string? ImageUrl,
    string WikidataUrl);

/// <param name="Error">Why there's nothing, when Wikidata couldn't be asked. The game can still be typed in.</param>
public sealed record BoardGameLookup(IReadOnlyList<BoardGameMatch> Matches, string? Error = null);
