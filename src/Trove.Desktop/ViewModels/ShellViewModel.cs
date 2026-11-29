using System.Reactive.Linq;
using MattEland.HopeLab.Avalonia.Connect;
using MattEland.HopeLab.Avalonia.ViewModels;
using ReactiveUI;
using Trove.Desktop.Services;

namespace Trove.Desktop.ViewModels;

/// <summary>What the window does with a page the web view is about to load.</summary>
public enum NavigationChoice
{
    /// <summary>Load it in the window, as with Trove's own pages.</summary>
    Load,

    /// <summary>Stop it and show the connect screen, for Trove's Change CORA address… button.</summary>
    ShowConnect,

    /// <summary>Stop it and open it in the computer's browser, for CORA's own pages.</summary>
    OpenInBrowser,
}

/// <summary>
/// The window's whole flow. The shared connect flow (<see cref="Connect"/>) owns the starting, connect and offline
/// screens: a saved address is checked at start, and if CORA answers, or doesn't but Trove has opened from it here
/// before (its service worker shows the saved board), Trove opens. This class adds what only a web view window has:
/// which pages load in it, a failed load meaning offline, the saved copy, and the page's theme.
/// </summary>
public sealed class ShellViewModel : ViewModelBase
{
    public const string Intro =
        "Trove's boards live in your CORA. Pick which one once and this window opens Trove from there every time.";

    private readonly TroveSettings settings;
    private readonly ICoraProbe probe;
    private Uri? trovePage;
    private int pageLoads;
    private bool offlineSinceLoad;
    private string theme;

    public ShellViewModel(TroveSettings settings, ICoraProbe probe, string version)
    {
        this.settings = settings;
        this.probe = probe;
        Version = version;
        Connect = new ConnectFlow<TroveSession>(
            new ConnectOptions
            {
                ServerName = "CORA",
                ProductName = "Trove",
                Mark = "◆",
                Example = "cora.your-tailnet.ts.net",
                Intro = Intro,
                Presets = KnownCoraServers.Presets,
                OffersOffline = true,
            },
            settings,
            new TroveOpener(probe, settings));
        Connect.Opened += (session, _) => OpenTrove(session.Origin);
        Connect.WhenAnyValue(c => c.Screen).Where(s => s == ConnectScreen.Offline).Subscribe(_ => offlineSinceLoad = true);
        // Cancel on the connect screen after Trove failed to load: the web view holds the failed page, so load Trove
        // again rather than show it as it is. (Cancel after Change CORA address keeps Trove where it was.)
        Connect.CancelCommand.Subscribe(_ =>
        {
            if (offlineSinceLoad && Connect.ShowsMain && Connect.Origin is { } origin) OpenTrove(origin);
        });
        theme = settings.Theme;
    }

    public string Version { get; }

    /// <summary>The starting, connect and offline screens; Trove shows while <c>Connect.ShowsMain</c>.</summary>
    public ConnectFlow<TroveSession> Connect { get; }

    /// <summary>The page the web view should load. Set again (with <see cref="PageLoads"/> moving on) each time Trove opens.</summary>
    public Uri? TrovePage
    {
        get => trovePage;
        private set => this.RaiseAndSetIfChanged(ref trovePage, value);
    }

    /// <summary>How many times the window has asked for Trove to load; the window loads the page when this moves.</summary>
    public int PageLoads
    {
        get => pageLoads;
        private set => this.RaiseAndSetIfChanged(ref pageLoads, value);
    }

    /// <summary>The CORA Trove is open from, as the routes compare it, or null before the first connect.</summary>
    public string? CoraOrigin => Connect.Origin is { } origin ? ShellRoutes.OriginOf(origin) : null;

    /// <summary>The theme the page last reported, for the window's own screens.</summary>
    public string Theme => theme;

    public Task StartAsync() => Connect.StartAsync();

    private void OpenTrove(Uri origin)
    {
        offlineSinceLoad = false;
        TrovePage = ShellRoutes.TrovePage(origin);
        PageLoads++;
        this.RaisePropertyChanged(nameof(CoraOrigin));
    }

    /// <summary>The web view is about to load a page: let it load, or stop it because the window handles it.</summary>
    public NavigationChoice OnNavigating(Uri? uri)
    {
        if (CoraOrigin is not { } origin)
        {
            return NavigationChoice.Load;
        }

        if (ShellRoutes.IsChangeAddress(uri, origin))
        {
            Connect.ShowConnect();
            return NavigationChoice.ShowConnect;
        }

        return ShellRoutes.IsCoraPage(uri, origin) ? NavigationChoice.OpenInBrowser : NavigationChoice.Load;
    }

    /// <summary>
    /// A load finished. Trove failing to load means offline. Trove saying its files are saved for offline means a saved
    /// copy exists from now on. On the first visit that takes a moment after the load (the page hands its files to the
    /// service worker once Trove has started), so the window asks again until it is.
    /// </summary>
    public async Task OnNavigatedAsync(Uri? uri, bool succeeded, bool savedForOffline)
    {
        if (CoraOrigin is not { } origin || !ShellRoutes.IsTrove(uri, origin) || !Connect.ShowsMain)
        {
            return;
        }

        if (succeeded)
        {
            if (savedForOffline && !settings.OpenedTrove)
            {
                // The window still works this run if it can't be written; it just asks again next start.
                settings.MarkOpened();
            }

            return;
        }

        if (await probe.CheckAsync(origin) == ProbeResult.Ready)
        {
            // CORA is there, so this wasn't CORA going away: a load cut short by another (two quick reloads, say).
            return;
        }

        var host = new Uri(origin).Authority;
        Connect.WentOffline(settings.OpenedTrove
            ? $"Trove couldn't load from {host}, and the copy this window saved couldn't be opened either. Check that this computer is on your tailnet, then try again."
            : $"Trove couldn't load from {host}, and this window has no saved copy of it yet. Check that this computer is on your tailnet, then try again.");
    }

    /// <summary>Whether a finished load was Trove itself, on this CORA, while the window shows it.</summary>
    public bool IsTroveLoad(Uri? uri) => Connect.ShowsMain && CoraOrigin is { } origin && ShellRoutes.IsTrove(uri, origin);

    /// <summary>The page's theme choice, read after each load, so the window's own screens match it next time.</summary>
    public Task OnThemeReportedAsync(string? reported)
    {
        if (!string.IsNullOrWhiteSpace(reported) && reported != theme)
        {
            // Kept for this run even if desktop.json can't be written.
            this.RaiseAndSetIfChanged(ref theme, reported, nameof(Theme));
            settings.SetTheme(reported);
        }

        return Task.CompletedTask;
    }
}
