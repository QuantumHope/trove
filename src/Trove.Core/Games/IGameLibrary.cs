namespace Trove.Core.Games;

/// <summary>Video games and the Steam connection, kept by CORA's Trove module.</summary>
public interface IGameLibrary
{
    /// <summary>The board: games with a state.</summary>
    Task<GameBoard> GetBoardAsync(CancellationToken cancellationToken = default);

    /// <summary>Every Steam game on the account, on the board or not.</summary>
    Task<SteamShelf> GetSteamShelfAsync(CancellationToken cancellationToken = default);

    /// <summary>Types a game in. It lands in the Backlog.</summary>
    /// <exception cref="ArgumentException">No name, or a detail is out of range; the message says which.</exception>
    Task<AddVideoGameResult> AddAsync(AddVideoGameRequest request, CancellationToken cancellationToken = default);

    /// <exception cref="KeyNotFoundException">No such game.</exception>
    /// <exception cref="InvalidOperationException">The module refused the move, such as a typed game to the Steam shelf.</exception>
    Task<VideoGame> MoveAsync(string id, MoveVideoGameRequest request, CancellationToken cancellationToken = default);

    /// <exception cref="KeyNotFoundException">No such game.</exception>
    Task<VideoGame> RateAsync(string id, RateVideoGameRequest request, CancellationToken cancellationToken = default);

    /// <summary>Removes a typed game. A Steam game goes back to the Steam shelf instead.</summary>
    /// <exception cref="KeyNotFoundException">No such game.</exception>
    /// <exception cref="InvalidOperationException">It's a Steam game.</exception>
    Task RemoveAsync(string id, CancellationToken cancellationToken = default);

    Task<SteamStatus> GetSteamAsync(CancellationToken cancellationToken = default);

    /// <summary>Connects a Steam profile and syncs it once. A profile Steam won't read comes back with its reason.</summary>
    Task<ConnectSteamResult> ConnectSteamAsync(ConnectSteamRequest request, CancellationToken cancellationToken = default);

    Task<SteamStatus> SetPreferencesAsync(SteamPreferencesRequest request, CancellationToken cancellationToken = default);

    /// <summary>Forgets the profile. Games on the board stay; games only on the Steam shelf go.</summary>
    Task DisconnectSteamAsync(CancellationToken cancellationToken = default);

    /// <summary>Reads the profile's games from Steam now.</summary>
    Task<SyncSteamResult> SyncSteamAsync(CancellationToken cancellationToken = default);
}
