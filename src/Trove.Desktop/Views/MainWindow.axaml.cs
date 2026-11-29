using System.ComponentModel;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using Trove.Desktop.Services;
using Trove.Desktop.ViewModels;

namespace Trove.Desktop.Views;

/// <summary>
/// Holds the one web view and passes what it does to <see cref="ShellViewModel"/>. The view model decides; this file
/// only wires the platform's web view to it: where it keeps its storage, the user agent token Trove looks for, the
/// change-address link, failed loads, new-window links (to the system browser) and the page's theme.
/// </summary>
public sealed partial class MainWindow : Window
{
    /// <summary>Reads Trove's theme choice; "" when the page isn't Trove.</summary>
    private const string ThemeScript = "(window.trove && window.trove.theme) ? window.trove.theme.get() : ''";

    /// <summary>"yes" once Trove's files are saved for offline (index.html and Trove.App.lib.module.js set it).</summary>
    private const string SavedScript = "(window.troveOffline && window.troveOffline.saved) ? 'yes' : ''";

    /// <summary>On a first visit Trove saves its files a moment after loading; how often and how long to ask.</summary>
    private static readonly TimeSpan SavedCheckEvery = TimeSpan.FromSeconds(2);
    private const int SavedChecks = 30;

    private readonly TroveHome home;
    private NativeWebView? webView;
    private bool adapterReady;
    private ShellViewModel? attached;
    private int loads;

    public MainWindow() : this(TroveHome.ForUser())
    {
    }

    public MainWindow(TroveHome home)
    {
        this.home = home;
        InitializeComponent();
        DataContextChanged += (_, _) => Attach();
    }

    private ShellViewModel? Shell => DataContext as ShellViewModel;

    private void Attach()
    {
        if (Shell is not { } shell || ReferenceEquals(shell, attached))
        {
            return;
        }

        if (attached is not null)
        {
            attached.PropertyChanged -= OnShellChanged;
        }

        attached = shell;
        shell.PropertyChanged += OnShellChanged;
        _ = shell.StartAsync();
    }

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (Shell is not { } shell)
        {
            return;
        }

        switch (e.PropertyName)
        {
            case nameof(ShellViewModel.Screen) when shell.ShowsTrove && !shell.KeepsPage:
            case nameof(ShellViewModel.TrovePage) when shell.ShowsTrove:
                ShowTrove(shell.TrovePage);
                break;
            case nameof(ShellViewModel.Screen) when shell.ShowsConnect && shell.UsesCustom:
                Address.Focus();
                Address.SelectAll();
                break;
            case nameof(ShellViewModel.UsesCustom) when shell.ShowsConnect && shell.UsesCustom && !Address.IsFocused:
                // Picking Custom shows the field; wait for it to be visible before giving it the caret.
                Dispatcher.UIThread.Post(() => Address.Focus());
                break;
            case nameof(ShellViewModel.Theme):
                if (Application.Current is { } app)
                {
                    WindowTheme.Apply(app, shell.Theme);
                }

                break;
        }
    }

    private void ShowTrove(Uri? page)
    {
        if (page is null)
        {
            return;
        }

        if (webView is null)
        {
            webView = CreateWebView();
            WebHost.Children.Add(webView);
        }

        if (adapterReady)
        {
            webView.Navigate(page);
        }
    }

    private NativeWebView CreateWebView()
    {
        var view = new NativeWebView();
        Directory.CreateDirectory(home.WebViewData);
        var version = DesktopVersion.Current;

        view.EnvironmentRequested += (_, e) =>
        {
            // Trove's saved board lives in this storage, so it's kept in Trove's folder, not a temporary one.
            switch (e)
            {
                case WindowsWebView2EnvironmentRequestedEventArgs w:
                    w.UserDataFolder = home.WebViewData;
                    break;
                case GtkWebViewEnvironmentRequestedEventArgs g:
                    g.BaseDataDirectory = Path.Combine(home.WebViewData, "data");
                    g.BaseCacheDirectory = Path.Combine(home.WebViewData, "cache");
                    g.ApplicationNameForUserAgent = ShellRoutes.UserAgentToken(version);
                    break;
                case LinuxWpeWebViewEnvironmentRequestedEventArgs l:
                    l.DataDirectory = Path.Combine(home.WebViewData, "data");
                    l.CacheDirectory = Path.Combine(home.WebViewData, "cache");
                    break;
                case AppleWKWebViewEnvironmentRequestedEventArgs a:
                    a.ApplicationNameForUserAgent = ShellRoutes.UserAgentToken(version);
                    break;
            }
        };

        view.AdapterCreated += (_, _) =>
        {
            // Where the engine reports no user agent yet, Gtk and WebKit on macOS carry the token from
            // ApplicationNameForUserAgent above.
            if (ShellRoutes.WithToken(view.UserAgent, version) is { } agent)
            {
                view.UserAgent = agent;
            }

            adapterReady = true;
            ShowTrove(Shell?.TrovePage);
        };

        view.NavigationStarted += (_, e) =>
        {
            switch (Shell?.OnNavigating(e.Request))
            {
                case NavigationChoice.ShowConnect:
                    e.Cancel = true;
                    break;
                case NavigationChoice.OpenInBrowser:
                    e.Cancel = true;
                    OpenInBrowser(e.Request);
                    break;
            }
        };

        view.NavigationCompleted += async (_, e) =>
        {
            if (Shell is not { } shell)
            {
                return;
            }

            // An async void handler: anything that escaped it would close the app.
            // Only Trove's own loads count, not the CORA pages and links the window cancelled and sent elsewhere.
            var load = shell.IsTroveLoad(e.Request) ? ++loads : loads;
            try
            {
                var saved = e.IsSuccess && await ReadScriptAsync(view, SavedScript) == "yes";
                await shell.OnNavigatedAsync(e.Request, e.IsSuccess, saved);
                if (e.IsSuccess)
                {
                    await shell.OnThemeReportedAsync(await ReadScriptAsync(view, ThemeScript));
                }

                // A first visit saves its files a moment after loading: ask until it says so, or another load starts.
                for (var i = 0; e.IsSuccess && !saved && i < SavedChecks && load == loads && shell.ShowsTrove; i++)
                {
                    await Task.Delay(SavedCheckEvery);
                    if (load == loads && await ReadScriptAsync(view, SavedScript) == "yes")
                    {
                        saved = true;
                        await shell.OnNavigatedAsync(e.Request, succeeded: true, savedForOffline: true);
                    }
                }
            }
            catch (Exception)
            {
                // A page that moved on mid-script, or a settings file that couldn't be written: the next load tries again.
            }
        };

        // Links that open a new tab (YouTube, the original article) go to the computer's own browser.
        view.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            OpenInBrowser(e.Request);
        };

        return view;
    }

    private async void OpenInBrowser(Uri? link)
    {
        if (link is not { Scheme: "https" or "http" })
        {
            return;
        }

        try
        {
            await Launcher.LaunchUriAsync(link);
        }
        catch (Exception)
        {
            // No browser could take it. Nothing in the window depends on it.
        }
    }

    private static async Task<string?> ReadScriptAsync(NativeWebView view, string script)
    {
        try
        {
            var raw = await view.InvokeScript(script);
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            // Some engines hand back the value JSON-encoded ("\"dark\""), others as it is.
            return raw.TrimStart().StartsWith('"') ? JsonSerializer.Deserialize<string>(raw) : raw;
        }
        catch (Exception)
        {
            // JSON the engine encoded oddly, or a page that navigated away while the script ran.
            return null;
        }
    }
}
