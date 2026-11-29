using MattEland.HopeLab.Avalonia.Connect;
using MattEland.HopeLab.Common;

namespace Trove.Desktop.Services;

/// <summary>An open Trove: the CORA it comes from, and whether CORA answered or the window's saved copy stands in.</summary>
public sealed record TroveSession(Uri Origin, bool FromSavedCopy);

/// <summary>
/// The window's half of the shared connect flow. CORA answering with Trove opens it. CORA not answering still opens
/// Trove when this window has loaded it from that CORA before, since Trove's service worker shows the saved board and
/// says how old it is.
/// </summary>
public sealed class TroveOpener(ICoraProbe probe, TroveSettings settings) : IServerOpener<TroveSession>
{
    public async Task<OpenResult<TroveSession>> OpenAsync(Uri origin, CancellationToken cancellationToken)
    {
        var host = origin.Authority;
        // A picked server's address is hidden on the screen, so only a typed one is worth checking.
        var typed = !KnownCoraServers.Presets.Any(p => ServerAddress.SameOrigin(p.Origin, origin));
        switch (await probe.CheckAsync(ShellRoutes.OriginOf(origin), cancellationToken))
        {
            case ProbeResult.Ready:
                return OpenResult<TroveSession>.Opened(new TroveSession(origin, FromSavedCopy: false));
            case ProbeResult.NoTrove:
                return OpenResult<TroveSession>.Refused(typed
                    ? $"{host} answered, but it doesn't serve Trove. Check the address, and that the Trove module is on in CORA."
                    : $"{host} answered, but it doesn't serve Trove. Check that the Trove module is on in CORA.");
            default:
                return ServerAddress.SameOrigin(origin, settings.Saved) && settings.OpenedTrove
                    ? OpenResult<TroveSession>.Opened(new TroveSession(origin, FromSavedCopy: true))
                    : OpenResult<TroveSession>.Unreachable(typed
                        ? $"Couldn't reach {host}, and this window has no saved copy of Trove from there yet. Check the address, and that this computer is on your tailnet."
                        : $"Couldn't reach {host}, and this window has no saved copy of Trove from there yet. Check that this computer is on your tailnet and that CORA is running.");
        }
    }
}
