using System.Reactive;
using ReactiveUI;
using Trove.Desktop.Services;

namespace Trove.Desktop.ViewModels;

/// <summary>Which of the window's faces is showing.</summary>
public enum ShellScreen
{
    /// <summary>Checking the saved address at start-up.</summary>
    Starting,

    /// <summary>The connect screen: first start, or "Change CORA address…" from Trove's Settings.</summary>
    Connect,

    /// <summary>Trove itself, in the web view.</summary>
    Trove,

    /// <summary>CORA can't be reached and this window has nothing saved to show.</summary>
    Offline,
}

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
/// The window's whole flow. A saved address is checked at start: if CORA answers, Trove opens; if it doesn't and
/// Trove has opened here before, Trove still opens, since its service worker shows the saved board and says how old it
/// is; otherwise the offline screen explains. The web view reports back through the On… methods.
/// </summary>
public sealed class ShellViewModel : ReactiveObject
{
    private readonly DesktopSettings settings;
    private readonly ICoraProbe probe;
    private DesktopPreferences preferences;
    private ShellScreen screen = ShellScreen.Starting;
    private bool connectOverTrove;
    private string addressText = "";
    private string? connectProblem;
    private bool isChecking;
    private string offlineTitle = "";
    private string offlineText = "";
    private CoraServerChoice serverChoice;
    private Uri? trovePage;

    public ShellViewModel(DesktopSettings settings, ICoraProbe probe, string version)
    {
        this.settings = settings;
        this.probe = probe;
        Version = version;
        preferences = settings.Load();
        addressText = preferences.CoraAddress ?? KnownCoraServers.Production;
        serverChoice = KnownCoraServers.ChoiceFor(addressText);

        var idle = this.WhenAnyValue(x => x.IsChecking, checking => !checking);
        ConnectCommand = ReactiveCommand.CreateFromTask(ConnectAsync, idle);
        CancelCommand = ReactiveCommand.Create(Cancel, idle);
        RetryCommand = ReactiveCommand.CreateFromTask(StartAsync, idle);
        ChangeAddressCommand = ReactiveCommand.Create(ShowConnect);

        // Without these, an error in a command (a settings file that can't be written) would close the app.
        ConnectCommand.ThrownExceptions.Subscribe(e => ConnectProblem = $"Couldn't save the address: {e.Message}");
        RetryCommand.ThrownExceptions.Subscribe(_ => Screen = ShellScreen.Offline);
    }

    public string Version { get; }

    /// <summary>
    /// True when Trove comes back on screen with the web view's page left as it was (cancelling Change CORA address),
    /// so the window shouldn't load <see cref="TrovePage"/> again.
    /// </summary>
    public bool KeepsPage { get; private set; }

    public ShellScreen Screen
    {
        get => screen;
        private set
        {
            this.RaiseAndSetIfChanged(ref screen, value);
            this.RaisePropertyChanged(nameof(ShowsConnect));
            this.RaisePropertyChanged(nameof(ShowsTrove));
            this.RaisePropertyChanged(nameof(ShowsOffline));
            this.RaisePropertyChanged(nameof(ShowsStarting));
        }
    }

    public bool ShowsStarting => Screen == ShellScreen.Starting;
    public bool ShowsConnect => Screen == ShellScreen.Connect;
    public bool ShowsTrove => Screen == ShellScreen.Trove;
    public bool ShowsOffline => Screen == ShellScreen.Offline;

    /// <summary>The address field.</summary>
    public string AddressText
    {
        get => addressText;
        set
        {
            this.RaiseAndSetIfChanged(ref addressText, value);
            ConnectProblem = null;
        }
    }

    /// <summary>
    /// Which CORA the screen points at. Set by the radio buttons, and from the saved address when the screen opens;
    /// typing doesn't change it, so the field stays put while a custom address is typed.
    /// </summary>
    public CoraServerChoice ServerChoice => serverChoice;

    /// <summary>The Production option. Picking it fills in that CORA's address.</summary>
    public bool UsesProduction
    {
        get => ServerChoice == CoraServerChoice.Production;
        set { if (value) PickServer(CoraServerChoice.Production); }
    }

    /// <summary>The Development option. Picking it fills in that CORA's address.</summary>
    public bool UsesDevelopment
    {
        get => ServerChoice == CoraServerChoice.Development;
        set { if (value) PickServer(CoraServerChoice.Development); }
    }

    /// <summary>The Custom option: the address field is for typing.</summary>
    public bool UsesCustom
    {
        get => ServerChoice == CoraServerChoice.Custom;
        set { if (value) PickServer(CoraServerChoice.Custom); }
    }

    public string ProductionHost => Host(KnownCoraServers.Production);

    public string DevelopmentHost => Host(KnownCoraServers.Development);

    /// <summary>
    /// Picks a CORA. A preset fills in its address; Custom keeps what's in the field as a starting point to edit.
    /// </summary>
    public void PickServer(CoraServerChoice choice)
    {
        if (KnownCoraServers.OriginOf(choice) is { } origin)
        {
            AddressText = origin;
        }

        SetServerChoice(choice);
    }

    /// <summary>Points the radio buttons at whatever the field holds: a preset's address shows as that preset.</summary>
    private void SyncServerChoice() => SetServerChoice(KnownCoraServers.ChoiceFor(AddressText));

    private void SetServerChoice(CoraServerChoice choice)
    {
        serverChoice = choice;
        this.RaisePropertyChanged(nameof(ServerChoice));
        this.RaisePropertyChanged(nameof(UsesProduction));
        this.RaisePropertyChanged(nameof(UsesDevelopment));
        this.RaisePropertyChanged(nameof(UsesCustom));
    }

    /// <summary>Why the last connect didn't work, under the field; null when there's nothing to say.</summary>
    public string? ConnectProblem
    {
        get => connectProblem;
        private set
        {
            this.RaiseAndSetIfChanged(ref connectProblem, value);
            this.RaisePropertyChanged(nameof(HasConnectProblem));
        }
    }

    public bool HasConnectProblem => ConnectProblem is not null;

    public bool IsChecking
    {
        get => isChecking;
        private set
        {
            this.RaiseAndSetIfChanged(ref isChecking, value);
            this.RaisePropertyChanged(nameof(ConnectLabel));
        }
    }

    public string ConnectLabel => IsChecking ? "Checking…" : "Connect";

    /// <summary>True when an address is already saved, so the connect screen is a change and can be cancelled.</summary>
    public bool CanCancel => preferences.CoraAddress is not null;

    /// <summary>The first line on the connect screen.</summary>
    public string ConnectTitle => CanCancel ? "Change CORA address" : "Connect to CORA";

    public string ConnectIntro => CanCancel
        ? "Trove opens from this CORA. Your boards, goals and settings stay in CORA, so another CORA has its own."
        : "Trove's boards live in your CORA. Pick which one once and this window opens Trove from there every time.";

    public string OfflineTitle
    {
        get => offlineTitle;
        private set => this.RaiseAndSetIfChanged(ref offlineTitle, value);
    }

    public string OfflineText
    {
        get => offlineText;
        private set => this.RaiseAndSetIfChanged(ref offlineText, value);
    }

    /// <summary>The page the web view should show while <see cref="Screen"/> is Trove.</summary>
    public Uri? TrovePage
    {
        get => trovePage;
        private set => this.RaiseAndSetIfChanged(ref trovePage, value);
    }

    /// <summary>The saved address, for the offline screen and the web view's checks.</summary>
    public string? CoraOrigin => preferences.CoraAddress;

    /// <summary>The theme the page last reported, for the window's own screens.</summary>
    public string Theme => preferences.Theme;

    public ReactiveCommand<Unit, Unit> ConnectCommand { get; }

    public ReactiveCommand<Unit, Unit> CancelCommand { get; }

    public ReactiveCommand<Unit, Unit> RetryCommand { get; }

    public ReactiveCommand<Unit, Unit> ChangeAddressCommand { get; }

    /// <summary>The start-up check, and Try again on the offline screen.</summary>
    public async Task StartAsync()
    {
        if (preferences.CoraAddress is not { } origin)
        {
            ShowConnect();
            return;
        }

        Screen = ShellScreen.Starting;
        var result = await probe.CheckAsync(origin);
        switch (result)
        {
            case ProbeResult.Ready:
            case ProbeResult.Unreachable when preferences.OpenedTrove:
                OpenTrove(origin);
                break;
            case ProbeResult.Unreachable:
                ShowOffline(
                    "CORA can't be reached",
                    $"This window hasn't opened Trove from {Host(origin)} yet, so it has no saved copy to show. Check that this computer is on your tailnet, then try again.");
                break;
            default:
                ShowOffline(
                    "Trove isn't at this address",
                    $"{Host(origin)} answered, but it doesn't serve Trove. Check that the Trove module is on in CORA, or change the address.");
                break;
        }
    }

    private async Task ConnectAsync()
    {
        if (!CoraAddress.TryParse(AddressText, out var origin, out var problem))
        {
            ConnectProblem = problem;
            return;
        }

        IsChecking = true;
        try
        {
            switch (await probe.CheckAsync(origin))
            {
                case ProbeResult.Ready:
                    var changed = !string.Equals(origin, preferences.CoraAddress, StringComparison.OrdinalIgnoreCase);
                    // A new CORA starts with no saved copy; the old one's is still in the web view's storage.
                    preferences = preferences with { CoraAddress = origin, OpenedTrove = !changed && preferences.OpenedTrove };
                    await SaveAsync();
                    AddressText = origin;
                    RaiseConnectText();
                    OpenTrove(origin);
                    break;
                case ProbeResult.NoTrove:
                    ConnectProblem = ServerChoice == CoraServerChoice.Custom
                        ? $"{Host(origin)} answered, but it doesn't serve Trove. Check the address, and that the Trove module is on in CORA."
                        : $"{Host(origin)} answered, but it doesn't serve Trove. Check that the Trove module is on in CORA.";
                    break;
                default:
                    ConnectProblem = ServerChoice == CoraServerChoice.Custom
                        ? $"Couldn't reach {Host(origin)}. Check the address, and that this computer is on your tailnet."
                        : $"Couldn't reach {Host(origin)}. Check that this computer is on your tailnet and that CORA is running.";
                    break;
            }
        }
        finally
        {
            IsChecking = false;
        }
    }

    private void Cancel()
    {
        if (preferences.CoraAddress is not { } origin)
        {
            return;
        }

        AddressText = origin;
        SyncServerChoice();
        if (connectOverTrove)
        {
            // The web view still holds Trove where the user left it (Settings), so show it again as it is.
            connectOverTrove = false;
            KeepsPage = true;
            Screen = ShellScreen.Trove;
            return;
        }

        OpenTrove(origin);
    }

    private void ShowConnect()
    {
        AddressText = preferences.CoraAddress ?? KnownCoraServers.Production;
        SyncServerChoice();
        ConnectProblem = null;
        RaiseConnectText();
        Screen = ShellScreen.Connect;
    }

    private void OpenTrove(string origin)
    {
        connectOverTrove = false;
        KeepsPage = false;
        TrovePage = CoraAddress.TrovePage(origin);
        Screen = ShellScreen.Trove;
    }

    private void ShowOffline(string title, string text)
    {
        OfflineTitle = title;
        OfflineText = text;
        Screen = ShellScreen.Offline;
    }

    /// <summary>The web view is about to load a page: let it load, or stop it because the window handles it.</summary>
    public NavigationChoice OnNavigating(Uri? uri)
    {
        if (preferences.CoraAddress is not { } origin)
        {
            return NavigationChoice.Load;
        }

        if (ShellRoutes.IsChangeAddress(uri, origin))
        {
            connectOverTrove = Screen == ShellScreen.Trove;
            ShowConnect();
            return NavigationChoice.ShowConnect;
        }

        return ShellRoutes.IsCoraPage(uri, origin) ? NavigationChoice.OpenInBrowser : NavigationChoice.Load;
    }

    /// <summary>
    /// A load finished. Trove failing to load means offline. Trove saying its files are saved for offline means a saved
    /// copy exists from now on. On the first visit that takes a moment after the load (the page hands its files to
    /// the service worker once Trove has started), so the window asks again until it is.
    /// </summary>
    public async Task OnNavigatedAsync(Uri? uri, bool succeeded, bool savedForOffline)
    {
        if (preferences.CoraAddress is not { } origin || !ShellRoutes.IsTrove(uri, origin) || Screen != ShellScreen.Trove)
        {
            return;
        }

        if (!succeeded && await probe.CheckAsync(origin) == ProbeResult.Ready)
        {
            // CORA is there, so this wasn't CORA going away: a load cut short by another (two quick reloads, say).
            return;
        }

        if (succeeded)
        {
            if (savedForOffline && !preferences.OpenedTrove)
            {
                preferences = preferences with { OpenedTrove = true };
                await SaveAsync();
            }

            return;
        }

        ShowOffline(
            "CORA can't be reached",
            preferences.OpenedTrove
                ? $"Trove couldn't load from {Host(origin)}, and the copy this window saved couldn't be opened either. Check that this computer is on your tailnet, then try again."
                : $"Trove couldn't load from {Host(origin)}, and this window has no saved copy of it yet. Check that this computer is on your tailnet, then try again.");
    }

    /// <summary>Whether a finished load was Trove itself, on this CORA, while the window shows it.</summary>
    public bool IsTroveLoad(Uri? uri) =>
        Screen == ShellScreen.Trove && preferences.CoraAddress is { } origin && ShellRoutes.IsTrove(uri, origin);

    /// <summary>The page's theme choice, read after each load, so the window's own screens match it next time.</summary>
    public async Task OnThemeReportedAsync(string? theme)
    {
        if (string.IsNullOrWhiteSpace(theme) || theme == preferences.Theme)
        {
            return;
        }

        preferences = preferences with { Theme = theme };
        this.RaisePropertyChanged(nameof(Theme));
        await SaveAsync();
    }

    private async Task SaveAsync()
    {
        try
        {
            await settings.SaveAsync(preferences);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The window still works this run; it just asks again next start.
        }
    }

    private void RaiseConnectText()
    {
        this.RaisePropertyChanged(nameof(CanCancel));
        this.RaisePropertyChanged(nameof(ConnectTitle));
        this.RaisePropertyChanged(nameof(ConnectIntro));
        this.RaisePropertyChanged(nameof(CoraOrigin));
    }

    private static string Host(string origin) => new Uri(origin).Authority;
}
