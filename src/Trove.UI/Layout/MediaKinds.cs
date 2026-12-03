namespace Trove.UI.Layout;

/// <summary>Placeholder names for the Library screen until the item model lands.</summary>
public static class MediaKinds
{
    public static IReadOnlyList<string> All { get; } = ["Books", "Video", "Movies and TV", "Games", "Board games", "Articles"];

    /// <summary>The same five words as the boards (<see cref="Trove.Core.Playthroughs.WatchStates.Label"/>).</summary>
    public static IReadOnlyList<string> Statuses { get; } = ["Backlog", "Up next", "In progress", "Done", "Skipped"];
}
