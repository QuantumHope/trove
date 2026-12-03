using System.Text.Json.Serialization;

namespace Trove.Core.Articles;

/// <summary>Where you are with an article. A link you save lands in <see cref="ReadNext"/> (Up next); feed articles land in <see cref="New"/>, shown as Backlog.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ReadState>))]
public enum ReadState
{
    New,
    ReadNext,
    Reading,
    Done,
    Ignored,
}

public static class ReadStates
{
    /// <summary>The board's columns, in order. Skipped articles (<see cref="ReadState.Ignored"/>) are kept out of the way.</summary>
    public static IReadOnlyList<ReadState> Columns { get; } = [ReadState.New, ReadState.ReadNext, ReadState.Reading, ReadState.Done];

    public static IReadOnlyList<ReadState> All { get; } = [.. Columns, ReadState.Ignored];

    /// <summary>The same five words as videos (<see cref="Playthroughs.WatchStates.Label"/>); the wire names stay as they were.</summary>
    public static string Label(this ReadState state) => state switch
    {
        ReadState.New => "Backlog",
        ReadState.ReadNext => "Up next",
        ReadState.Reading => "In progress",
        ReadState.Done => "Done",
        ReadState.Ignored => "Skipped",
        _ => state.ToString(),
    };

    /// <summary>The card's one-tap move: the next step along the list, or null when it's finished.</summary>
    public static (ReadState To, string Label)? Forward(this ReadState state) => state switch
    {
        ReadState.New => (ReadState.ReadNext, "Up next"),
        ReadState.ReadNext => (ReadState.Reading, "Start reading"),
        ReadState.Reading => (ReadState.Done, "Mark done"),
        ReadState.Ignored => (ReadState.New, "Restore"),
        _ => null,
    };
}
