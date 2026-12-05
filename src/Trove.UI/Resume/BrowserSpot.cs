using Trove.Core.Resume;

namespace Trove.UI.Resume;

/// <summary>
/// A video's spot as player.js keeps it in this browser: seconds, and when it was taken in milliseconds since 1970
/// (0 for a spot saved before spots had a time), and whether CORA took this very spot.
/// </summary>
public sealed record BrowserSpot(double Seconds, double At, bool Saved = false)
{
    public LocalSpot ToLocal() => new(
        (decimal)Math.Floor(Seconds),
        At > 0 ? DateTimeOffset.FromUnixTimeMilliseconds((long)At) : DateTimeOffset.UnixEpoch,
        Saved);
}
