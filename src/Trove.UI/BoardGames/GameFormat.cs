using System.Globalization;
using Trove.Core.BoardGames;

namespace Trove.UI.BoardGames;

/// <summary>A game's facts the way the shelf says them: "2–4 players", "45 min", "3 plays".</summary>
public static class GameFormat
{
    public static string? Players(int? min, int? max) => (min, max) switch
    {
        (null, null) => null,
        ({ } a, { } b) when a == b => a == 1 ? "1 player" : $"{a} players",
        ({ } a, { } b) => $"{a}–{b} players",
        ({ } a, null) => $"{a}+ players",
        (null, { } b) => b == 1 ? "1 player" : $"Up to {b} players",
    };

    public static string? Minutes(int? minutes) => minutes switch
    {
        null => null,
        < 60 => $"{minutes} min",
        _ when minutes % 60 == 0 => minutes == 60 ? "1 hr" : $"{minutes / 60} hr",
        _ => $"{minutes / 60} hr {minutes % 60} min",
    };

    public static string? Year(int? year) => year switch
    {
        null => null,
        < 0 => $"{-year} BCE",
        _ => year.Value.ToString(CultureInfo.InvariantCulture),
    };

    public static string Plays(int count) => count switch
    {
        0 => "Not played yet",
        1 => "1 play",
        _ => $"{count} plays",
    };

    public static string Day(DateOnly day) => day.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

    /// <summary>
    /// The line under the name: year, players and length, the ones that are known. The game's own page adds the
    /// designers; on the board they made most rows wrap to a third line.
    /// </summary>
    public static string Facts(BoardGame game, bool withDesigners = false) =>
        Join(Year(game.Year), Players(game.MinPlayers, game.MaxPlayers), Minutes(game.PlayMinutes), withDesigners ? game.Designers : null);

    public static string Facts(BoardGameMatch match) =>
        Join(Year(match.Year), Players(match.MinPlayers, match.MaxPlayers), Minutes(match.PlayMinutes), match.Designers);

    private static string Join(params string?[] parts) => string.Join(" · ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));

    /// <summary>What stands in for a game with no picture: its first letter.</summary>
    public static string Initial(string name) =>
        name.FirstOrDefault(char.IsLetterOrDigit) is var c and not '\0' ? char.ToUpperInvariant(c).ToString() : "?";
}
