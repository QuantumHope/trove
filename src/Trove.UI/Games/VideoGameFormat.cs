using Trove.Core.Games;
using Trove.UI.Playthroughs;

namespace Trove.UI.Games;

/// <summary>A video game's facts the way a card says them.</summary>
public static class VideoGameFormat
{
    /// <summary>"Played today", "Played 3 days ago"; null when Steam doesn't know.</summary>
    public static string? LastPlayed(DateTimeOffset? at, DateTimeOffset now) =>
        at is { } played ? $"Played {VideoFormat.Ago(played, now)}" : null;

    /// <summary>The line under a game's name: hours played and when last played, the ones that say something.</summary>
    public static string Facts(VideoGame game, DateTimeOffset now)
    {
        // A typed game has no hours to tell; "Not played yet" would say something Trove doesn't know.
        var parts = new List<string>();
        if (game.IsSteam || game.PlaytimeMinutes > 0)
        {
            parts.Add(VideoGameStates.Playtime(game.PlaytimeMinutes));
        }

        if (LastPlayed(game.LastPlayedAt, now) is { } played)
        {
            parts.Add(played);
        }

        return string.Join(" · ", parts);
    }

    // Small words that would make initials say nothing: "The Legend of Zelda" is LZ, not LO.
    private static readonly HashSet<string> SmallWords = new(StringComparer.OrdinalIgnoreCase) { "the", "a", "an", "of", "and", "to", "in", "on", "for", "&" };

    /// <summary>What stands in for missing art: the first letters of the name's first two words, as on a book.</summary>
    public static string Initials(string name)
    {
        var letters = name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => !SmallWords.Contains(w) && char.IsLetterOrDigit(w[0]))
            .Take(2)
            .Select(w => char.ToUpperInvariant(w[0]));
        var initials = string.Concat(letters);
        return initials.Length > 0 ? initials : "?";
    }

    /// <summary>"Synced just now", "Synced 5 min ago", "Synced 3 hours ago", "Synced 2 days ago", or "Not synced yet".</summary>
    public static string Synced(DateTimeOffset? at, DateTimeOffset now)
    {
        if (at is not { } when)
        {
            return "Not synced yet";
        }

        var since = now - when;
        return since.TotalMinutes switch
        {
            < 1 => "Synced just now",
            < 60 => $"Synced {(int)since.TotalMinutes} min ago",
            < 120 => "Synced 1 hour ago",
            < 24 * 60 => $"Synced {(int)since.TotalHours} hours ago",
            _ => $"Synced {VideoFormat.Ago(when, now)}",
        };
    }

    /// <summary>"1 game", "1,204 games".</summary>
    public static string GameCount(int count) => count == 1 ? "1 game" : $"{count:N0} games";

    /// <summary>What a Steam sync did, in one sentence for the note after Sync now.</summary>
    public static string Synced(SyncSteamResult result)
    {
        var parts = new List<string>();
        if (result.Added > 0)
        {
            parts.Add(result.Added == 1 ? "1 new game" : $"{result.Added:N0} new games");
        }

        if (result.PulledIn > 0)
        {
            parts.Add(result.PulledIn == 1 ? "1 moved to In progress" : $"{result.PulledIn:N0} moved to In progress");
        }

        return parts.Count == 0 ? "Steam is up to date." : $"Synced with Steam: {string.Join(", ", parts)}.";
    }
}
