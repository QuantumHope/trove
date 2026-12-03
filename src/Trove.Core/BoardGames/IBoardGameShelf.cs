namespace Trove.Core.BoardGames;

/// <summary>The board game shelf's data, kept by CORA's Trove module.</summary>
public interface IBoardGameShelf
{
    Task<BoardGameShelf> GetShelfAsync(CancellationToken cancellationToken = default);

    /// <exception cref="KeyNotFoundException">No such game.</exception>
    Task<BoardGame> GetAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Games on Wikidata whose name matches. Wikidata being out of reach is an answer, not an error.</summary>
    /// <exception cref="ArgumentException">The search is too short or too long; the message says which.</exception>
    Task<BoardGameLookup> LookUpAsync(string query, CancellationToken cancellationToken = default);

    /// <exception cref="ArgumentException">A detail is missing or out of range; the message says which.</exception>
    Task<AddBoardGameResult> AddAsync(AddBoardGameRequest request, CancellationToken cancellationToken = default);

    /// <exception cref="KeyNotFoundException">No such game.</exception>
    /// <exception cref="ArgumentException">A detail is missing or out of range.</exception>
    Task<BoardGame> UpdateAsync(string id, UpdateBoardGameRequest request, CancellationToken cancellationToken = default);

    /// <exception cref="KeyNotFoundException">No such game.</exception>
    Task<BoardGame> MoveAsync(string id, MoveBoardGameRequest request, CancellationToken cancellationToken = default);

    /// <exception cref="KeyNotFoundException">No such game.</exception>
    Task<BoardGame> RateAsync(string id, RateBoardGameRequest request, CancellationToken cancellationToken = default);

    /// <summary>Logs a play. A game that hadn't started (Backlog, Up next or Skipped) moves to In progress.</summary>
    /// <exception cref="KeyNotFoundException">No such game.</exception>
    /// <exception cref="ArgumentException">The day is in the future or a field is too long.</exception>
    Task<BoardGame> LogPlayAsync(string id, LogPlayRequest request, CancellationToken cancellationToken = default);

    /// <summary>Removes one play. The game stays where it is.</summary>
    /// <exception cref="KeyNotFoundException">No such game or play.</exception>
    Task<BoardGame> RemovePlayAsync(string id, string playId, CancellationToken cancellationToken = default);

    /// <summary>Takes the game off the shelf, with its plays.</summary>
    /// <exception cref="KeyNotFoundException">No such game.</exception>
    Task RemoveAsync(string id, CancellationToken cancellationToken = default);
}
