using System.Text.Json.Serialization;

namespace Trove.Core.Playthroughs;

/// <summary>Where you are with a playthrough video. New videos land in <see cref="New"/>, shown as Backlog, until you sort them.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<WatchState>))]
public enum WatchState
{
    New,
    WatchNext,
    InProgress,
    Done,
    Ignored,
}

public static class WatchStates
{
    /// <summary>The board's columns, in order. Skipped videos (<see cref="WatchState.Ignored"/>) are kept out of the way.</summary>
    public static IReadOnlyList<WatchState> Columns { get; } = [WatchState.New, WatchState.WatchNext, WatchState.InProgress, WatchState.Done];

    public static IReadOnlyList<WatchState> All { get; } = [.. Columns, WatchState.Ignored];

    /// <summary>
    /// The words people see. Every kind in Trove uses the same five (Backlog, Up next, In progress, Done, Skipped); the
    /// names on the wire stay as they were, so CORA's module and older apps keep working.
    /// </summary>
    public static string Label(this WatchState state) => state switch
    {
        WatchState.New => "Backlog",
        WatchState.WatchNext => "Up next",
        WatchState.InProgress => "In progress",
        WatchState.Done => "Done",
        WatchState.Ignored => "Skipped",
        _ => state.ToString(),
    };

    /// <summary>A row's one-tap move: the next step along the list, or null when it's finished.</summary>
    public static (WatchState To, string Label)? Forward(this WatchState state) => state switch
    {
        WatchState.New => (WatchState.WatchNext, "Up next"),
        WatchState.WatchNext => (WatchState.InProgress, "Start"),
        WatchState.InProgress => (WatchState.Done, "Mark done"),
        WatchState.Ignored => (WatchState.New, "Restore"),
        _ => null,
    };

    /// <summary>A rating can be given or changed only once you've started watching.</summary>
    public static bool CanRate(this WatchState state) => state is WatchState.InProgress or WatchState.Done;
}
