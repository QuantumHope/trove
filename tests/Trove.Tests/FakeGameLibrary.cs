using Trove.Core.Games;

namespace Trove.Tests;

/// <summary>A game library in memory: two typed games, three Steam games (one on the board), and a connected profile.</summary>
internal sealed class FakeGameLibrary : IGameLibrary
{
    public static readonly DateTimeOffset Added = DateTimeOffset.Parse("2026-11-20T12:00:00Z");

    private readonly List<VideoGame> games =
    [
        GameBoardTests.Steam("hades", "Hades", 1145360, VideoGameState.InProgress, minutes: 750, pulledIn: true) with { LastPlayedAt = Added.AddDays(10) },
        GameBoardTests.Steam("celeste", "Celeste", 504230, null, minutes: 1_200) with { LastPlayedAt = Added.AddDays(-30) },
        GameBoardTests.Steam("outer", "Outer Wilds", 753640, null, minutes: 0),
        GameBoardTests.Typed("zelda", "Tears of the Kingdom", VideoGameState.UpNext, owned: true),
        GameBoardTests.Typed("silksong", "Hollow Knight: Silksong", VideoGameState.Backlog, owned: false),
    ];

    private int next;

    public SteamStatus Status { get; set; } = new(
        KeySet: true, SteamId: "76561197960287930", PersonaName: "Hope", AvatarUrl: null, ProfileUrl: "https://steamcommunity.com/id/hope",
        PullInPlayed: true, ShelfCount: 3, LastSyncedAt: Added, LastError: null, CanSetKey: true);

    // Like the module, only api/steam says whether the caller is CORA's admin; every other answer says no.
    private SteamStatus Answer => Status with { CanSetKey = false };

    public List<AddVideoGameRequest> Adds { get; } = [];
    public List<(string Id, VideoGameState? State, DateOnly? Today)> Moves { get; } = [];
    public List<(string Id, decimal? Rating)> Ratings { get; } = [];
    public List<string> Removed { get; } = [];
    public List<ConnectSteamRequest> Connects { get; } = [];
    public List<bool> Preferences { get; } = [];
    public int Syncs { get; private set; }
    public int Disconnects { get; private set; }
    public string? ConnectError { get; set; }
    public string? RateFailure { get; set; }
    public string? LoadFailure { get; set; }
    public string? PreferencesFailure { get; set; }

    public void Clear() => games.Clear();

    public void Disconnect() => Status = Status with { SteamId = null, PersonaName = null, ShelfCount = 0, LastSyncedAt = null };

    /// <summary>Adds a game behind the page's back, as a Steam sync or another device would.</summary>
    public void Seed(VideoGame game) => games.Add(game);

    public VideoGame Find(string id) => games.FirstOrDefault(g => g.Id == id) ?? throw new KeyNotFoundException("That game isn't in Trove any more.");

    public Task<GameBoard> GetBoardAsync(CancellationToken cancellationToken = default)
    {
        if (LoadFailure is not null)
        {
            throw new HttpRequestException(LoadFailure);
        }

        return Task.FromResult(new GameBoard([.. games.Where(g => g.State is not null)], Answer));
    }

    public Task<SteamShelf> GetSteamShelfAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new SteamShelf(Status.Connected ? [.. games.Where(g => g.IsSteam)] : [], Answer));

    public Task<AddVideoGameResult> AddAsync(AddVideoGameRequest request, CancellationToken cancellationToken = default)
    {
        Adds.Add(request);
        if (games.FirstOrDefault(g => string.Equals(g.Name, request.Name, StringComparison.OrdinalIgnoreCase)) is { } existing)
        {
            return Task.FromResult(new AddVideoGameResult(existing, AlreadyAdded: true));
        }

        var game = GameBoardTests.Typed($"new{++next}", request.Name!, VideoGameState.Backlog, request.Owned) with { ImageUrl = request.ImageUrl };
        games.Add(game);
        return Task.FromResult(new AddVideoGameResult(game, AlreadyAdded: false));
    }

    public Task<VideoGame> MoveAsync(string id, MoveVideoGameRequest request, CancellationToken cancellationToken = default)
    {
        Moves.Add((id, request.State, request.Today));
        var game = Find(id);
        if (request.State is null && !game.IsSteam)
        {
            throw new InvalidOperationException("A game you typed in can't go to the Steam shelf.");
        }

        var rating = request.State.CanRate() ? game.Rating : null;
        var finished = request.State == VideoGameState.Done ? request.Today : null;
        return Task.FromResult(Replace(game with { State = request.State, Rating = rating, FinishedOn = finished }));
    }

    public Task<VideoGame> RateAsync(string id, RateVideoGameRequest request, CancellationToken cancellationToken = default)
    {
        Ratings.Add((id, request.Rating));
        if (RateFailure is not null)
        {
            throw new HttpRequestException(RateFailure);
        }

        return Task.FromResult(Replace(Find(id) with { Rating = request.Rating }));
    }

    public Task RemoveAsync(string id, CancellationToken cancellationToken = default)
    {
        Removed.Add(id);
        if (Find(id).IsSteam)
        {
            throw new InvalidOperationException("A Steam game stays on your Steam shelf; move it there instead.");
        }

        games.RemoveAll(g => g.Id == id);
        return Task.CompletedTask;
    }

    public Task<SteamStatus> GetSteamAsync(CancellationToken cancellationToken = default) => Task.FromResult(Status);

    public Task<ConnectSteamResult> ConnectSteamAsync(ConnectSteamRequest request, CancellationToken cancellationToken = default)
    {
        Connects.Add(request);
        if (ConnectError is not null)
        {
            return Task.FromResult(new ConnectSteamResult(false, ConnectError, Answer));
        }

        Status = Status with { SteamId = "76561197960287930", PersonaName = "Hope", PullInPlayed = request.PullInPlayed, ShelfCount = 3, LastSyncedAt = Added };
        return Task.FromResult(new ConnectSteamResult(true, null, Answer));
    }

    public Task<SteamStatus> SetPreferencesAsync(SteamPreferencesRequest request, CancellationToken cancellationToken = default)
    {
        Preferences.Add(request.PullInPlayed);
        if (PreferencesFailure is not null)
        {
            throw new HttpRequestException(PreferencesFailure);
        }

        Status = Status with { PullInPlayed = request.PullInPlayed };
        return Task.FromResult(Answer);
    }

    public Task DisconnectSteamAsync(CancellationToken cancellationToken = default)
    {
        Disconnects++;
        Disconnect();
        games.RemoveAll(g => g.IsSteam && g.State is null);
        return Task.CompletedTask;
    }

    public Task<SyncSteamResult> SyncSteamAsync(CancellationToken cancellationToken = default)
    {
        Syncs++;
        Status = Status with { LastSyncedAt = DateTimeOffset.UtcNow };
        return Task.FromResult(new SyncSteamResult(Answer, Added: 2, PulledIn: 1, Updated: 5));
    }

    private VideoGame Replace(VideoGame game)
    {
        games[games.FindIndex(g => g.Id == game.Id)] = game;
        return game;
    }
}
