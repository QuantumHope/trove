using System.Text.Json.Serialization;

namespace Trove.Core.Games;

/// <summary>
/// Where a video game sits on the board: the same five words as every other kind. The wire shapes in this file match
/// CORA's Trove module (<c>CORA.Trove.Games</c>) field for field: the app and the module live in different repositories,
/// so the JSON is the contract (ADR-126). Board games are a kind of their own (<see cref="BoardGames.GameState"/>).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<VideoGameState>))]
public enum VideoGameState
{
    Backlog,
    UpNext,
    InProgress,
    Done,
    Skipped,
}

/// <summary>
/// A game on one account. A null <paramref name="State"/> means it's only on the Steam shelf, not on the board.
/// </summary>
/// <param name="Id">A 16-character id the module made when it first saw the game.</param>
/// <param name="SteamAppId">The game's Steam app id; null for a game typed in.</param>
/// <param name="ImageUrl">Steam's header art for a Steam game, or a link typed in.</param>
/// <param name="Owned">Steam games are always owned; a typed game is owned or on the wishlist.</param>
/// <param name="Rating">0.25 to 5 stars in quarter steps, only In progress or Done.</param>
/// <param name="FinishedOn">The day it moved into Done; cleared when it moves out.</param>
/// <param name="PlaytimeMinutes">Steam's playtime_forever; 0 for a typed game.</param>
/// <param name="RecentMinutes">Steam's playtime_2weeks; 0 when Steam sent none.</param>
/// <param name="LastPlayedAt">Steam's rtime_last_played, when Steam knows it.</param>
/// <param name="PulledInBySteam">The Steam sync put it on the board because it was played.</param>
/// <param name="OnSteam">False when a Steam game no longer shows in the owned list. It's kept, marked.</param>
public sealed record VideoGame(
    string Id,
    string Name,
    int? SteamAppId,
    string? ImageUrl,
    bool Owned,
    VideoGameState? State,
    decimal? Rating,
    DateOnly? FinishedOn,
    int PlaytimeMinutes,
    int RecentMinutes,
    DateTimeOffset? LastPlayedAt,
    bool PulledInBySteam,
    DateTimeOffset AddedAt,
    bool OnSteam)
{
    /// <summary>Whether it came from Steam rather than being typed in.</summary>
    [JsonIgnore]
    public bool IsSteam => SteamAppId is not null;

    /// <summary>The game's page in the Steam store, for a Steam game.</summary>
    [JsonIgnore]
    public string? SteamStoreUrl => SteamAppId is { } app ? $"https://store.steampowered.com/app/{app}/" : null;
}

/// <summary>Where Steam stands for this account and for the module.</summary>
/// <param name="KeySet">The module has a Steam key, saved in CORA Admin or in configuration.</param>
/// <param name="SteamId">This account's 17-digit SteamID64; null when no profile is connected.</param>
/// <param name="PullInPlayed">"Bring games I play onto the board" (on by default).</param>
/// <param name="ShelfCount">Steam games known for this account.</param>
/// <param name="LastError">Why the last sync failed, in a plain sentence.</param>
/// <param name="CanSetKey">The caller is CORA's admin, so the key's page in CORA is theirs to open.</param>
public sealed record SteamStatus(
    bool KeySet,
    string? SteamId,
    string? PersonaName,
    string? AvatarUrl,
    string? ProfileUrl,
    bool PullInPlayed,
    int ShelfCount,
    DateTimeOffset? LastSyncedAt,
    string? LastError,
    bool CanSetKey)
{
    [JsonIgnore]
    public bool Connected => SteamId is not null;
}

/// <summary>The board: every game with a state.</summary>
public sealed record GameBoard(IReadOnlyList<VideoGame> Games, SteamStatus Steam);

/// <summary>Every Steam game on the account, on the board or not.</summary>
public sealed record SteamShelf(IReadOnlyList<VideoGame> Games, SteamStatus Steam);

/// <param name="Profile">A 17-digit id, a steamcommunity.com/profiles/ or /id/ link, or a bare custom name.</param>
public sealed record ConnectSteamRequest(string? Profile, bool PullInPlayed = true);

/// <param name="Error">Why it didn't connect, in a plain sentence.</param>
public sealed record ConnectSteamResult(bool Connected, string? Error, SteamStatus Steam);

public sealed record SteamPreferencesRequest(bool PullInPlayed);

/// <summary>A game typed in. It goes to the Backlog.</summary>
public sealed record AddVideoGameRequest(string? Name, bool Owned = false, string? ImageUrl = null);

/// <param name="AlreadyAdded">A game with that name was there already.</param>
public sealed record AddVideoGameResult(VideoGame Game, bool AlreadyAdded);

/// <summary>
/// A move. A null <paramref name="State"/> sends a Steam game back to the Steam shelf (a typed game can't go there).
/// <paramref name="Today"/> is the person's own date, recorded when the move is into Done.
/// </summary>
public sealed record MoveVideoGameRequest(VideoGameState? State, DateOnly? Today = null);

public sealed record RateVideoGameRequest(decimal? Rating);

/// <summary>What a sync did: games new to the shelf, games it put on the board, and games whose numbers changed.</summary>
public sealed record SyncSteamResult(SteamStatus Steam, int Added, int PulledIn, int Updated);
