using System.Text.Json.Serialization;

namespace Trove.Core.MoviesTv;

// The wire shapes in this file match CORA's Trove module (CORA.Trove.MoviesTv) field for field: the app and the module
// live in different repositories, so the JSON is the contract (ADR-126). Movies come from Wikidata and shows from
// TVmaze, both through the module; either can be typed in instead.

/// <summary>Where a movie or a show sits on the board: the same five words as every other kind.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ScreenState>))]
public enum ScreenState
{
    Backlog,
    UpNext,
    InProgress,
    Done,
    Skipped,
}

/// <summary>A movie on the board.</summary>
/// <param name="Directors">Who directed it, as one line.</param>
/// <param name="ImageUrl">A poster: Wikimedia Commons for a movie found on Wikidata (most have none), or a link typed in.</param>
/// <param name="WikidataId">The Wikidata item the details came from; null for a movie typed in.</param>
/// <param name="Owned">Whether a copy is in the collection, separate from the state.</param>
/// <param name="WatchedOn">The day it moved to Done; cleared when it leaves Done.</param>
public sealed record Movie(
    string Id,
    string Title,
    int? Year,
    string? Directors,
    int? RuntimeMinutes,
    string? ImageUrl,
    string? WikidataId,
    string? ImdbId,
    bool Owned,
    ScreenState State,
    decimal? Rating,
    DateOnly? WatchedOn,
    DateTimeOffset AddedAt)
{
    public string? WikidataUrl => WikidataId is null ? null : "https://www.wikidata.org/wiki/" + WikidataId;
}

/// <summary>An episode named by its place: season 2, episode 4.</summary>
public sealed record EpisodeRef(int Season, int Number);

public sealed record Episode(int Season, int Number, string? Name, DateOnly? AirDate, int? RuntimeMinutes);

/// <summary>A TV show on the board.</summary>
/// <param name="Status">TVmaze's word ("Running", "Ended", ...), or null for a show typed in.</param>
/// <param name="WatchedThrough">The last episode watched, in order; null when none has been.</param>
/// <param name="NextEpisode">The first episode after <paramref name="WatchedThrough"/> in the stored list; null when
/// caught up or when there's no list.</param>
/// <param name="EpisodeCount">Episodes in the stored list; 0 for a show typed in.</param>
/// <param name="WatchedCount">Episodes up to and including <paramref name="WatchedThrough"/>.</param>
public sealed record Show(
    string Id,
    string Title,
    int? Year,
    string? Network,
    string? Status,
    string? ImageUrl,
    int? TvmazeId,
    string? TvmazeUrl,
    bool Owned,
    ScreenState State,
    decimal? Rating,
    EpisodeRef? WatchedThrough,
    Episode? NextEpisode,
    int EpisodeCount,
    int WatchedCount,
    DateTimeOffset AddedAt,
    DateTimeOffset? EpisodesCheckedAt);

/// <summary>A show with its whole episode list, in (season, number) order.</summary>
public sealed record ShowDetail(Show Show, IReadOnlyList<Episode> Episodes);

public sealed record MoviesTvBoard(IReadOnlyList<Movie> Movies, IReadOnlyList<Show> Shows);

/// <summary>A movie to put on the board. Only the title is needed; a pick from the lookup carries its Wikidata id.</summary>
public sealed record AddMovieRequest(
    string? Title,
    int? Year = null,
    string? Directors = null,
    int? RuntimeMinutes = null,
    string? ImageUrl = null,
    bool Owned = false,
    string? WikidataId = null,
    string? ImdbId = null);

/// <param name="AlreadyAdded">The movie was on the board already; a skipped one moves back to the Backlog.</param>
public sealed record AddMovieResult(Movie Movie, bool AlreadyAdded);

/// <summary>A movie's details, as edited. Every field is replaced; the Wikidata item it came from is kept.</summary>
public sealed record UpdateMovieRequest(string? Title, int? Year, string? Directors, int? RuntimeMinutes, string? ImageUrl, bool Owned);

/// <summary>
/// Moving into Done records <c>WatchedOn ?? Today</c> (the module's own date when both are missing); moving out of Done
/// clears it. Undo sends the old <paramref name="WatchedOn"/> back.
/// </summary>
public sealed record MoveMovieRequest(ScreenState State, DateOnly? Today = null, DateOnly? WatchedOn = null);

/// <summary>A rating for a movie or a show: 0.25 to 5 stars in quarter steps, or null to clear it.</summary>
public sealed record RateRequest(decimal? Rating);

/// <summary>A movie Wikidata knows, offered while adding one.</summary>
public sealed record MovieMatch(
    string WikidataId,
    string Title,
    string? Description,
    int? Year,
    string? Directors,
    int? RuntimeMinutes,
    string? ImageUrl,
    string? ImdbId,
    string WikidataUrl);

/// <param name="Error">Why there's nothing, when Wikidata couldn't be asked. The movie can still be typed in.</param>
public sealed record MovieLookup(IReadOnlyList<MovieMatch> Matches, string? Error = null);

/// <summary>
/// A show to put on the board. With <paramref name="TvmazeId"/> the module reads the show and its episodes from TVmaze
/// itself; the other fields are its fallback when TVmaze can't be reached (the show goes on typed, with no episodes,
/// and can be checked again later).
/// </summary>
public sealed record AddShowRequest(
    string? Title,
    int? Year = null,
    string? Network = null,
    string? ImageUrl = null,
    bool Owned = false,
    int? TvmazeId = null);

/// <param name="AlreadyAdded">The show was on the board already; a skipped one moves back to the Backlog.</param>
public sealed record AddShowResult(Show Show, bool AlreadyAdded);

/// <summary>A show's details, as edited. Every field is replaced; the TVmaze show and its episodes are kept.</summary>
public sealed record UpdateShowRequest(string? Title, int? Year, string? Network, string? ImageUrl, bool Owned);

/// <summary>Moving a show by hand doesn't change which episodes are watched.</summary>
public sealed record MoveShowRequest(ScreenState State);

/// <summary>
/// The last episode watched. Both null clears the progress; otherwise it must name an episode in the stored list.
/// <paramref name="Today"/> is the person's date, sent as books and plays send it.
/// </summary>
public sealed record ProgressRequest(int? Season, int? Number, DateOnly? Today = null);

/// <summary>A show TVmaze knows, offered while adding one.</summary>
/// <param name="Summary">Plain text with TVmaze's tags taken out, at most 300 characters.</param>
public sealed record ShowMatch(
    int TvmazeId,
    string Title,
    int? Year,
    string? Network,
    string? Status,
    string? ImageUrl,
    string? Summary,
    string TvmazeUrl);

/// <param name="Error">Why there's nothing, when TVmaze couldn't be asked. The show can still be typed in.</param>
public sealed record ShowLookup(IReadOnlyList<ShowMatch> Matches, string? Error = null);
