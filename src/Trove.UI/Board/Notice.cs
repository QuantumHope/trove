namespace Trove.UI.Board;

/// <summary>
/// A short note at the bottom of the screen after a change, such as "Moved Silent Hill f to Up next", with Undo when
/// the change can be put back and an optional link (into CORA, say). Errors stay in banners, where they wait to be read.
/// </summary>
public sealed record Notice(string Text, Func<Task>? Undo = null, (string Label, string Href)? Link = null)
{
    /// <summary>How long a note stays before it goes by itself.</summary>
    public static TimeSpan Lasts { get; } = TimeSpan.FromSeconds(8);
}
