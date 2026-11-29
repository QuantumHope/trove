using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using MattEland.HopeLab.Avalonia.Theming;
using Trove.Desktop.Services;
using Trove.Desktop.ViewModels;
using Trove.Desktop.Views;

namespace Trove.Desktop;

public sealed class App : Application
{
    /// <summary>Dresses the window's own screens in the theme Trove's page uses ("system" or a shared theme id).</summary>
    public ThemeService? Themes { get; private set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        Themes = new ThemeService(this);
        Themes.Apply(null);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var home = TroveHome.ForUser();
            var shell = new ShellViewModel(new TroveSettings(home.SettingsFile), new CoraProbe(new HttpClient()), DesktopVersion.Current);
            Themes!.Apply(shell.Theme);
            if (PlatformSettings is { } platform)
            {
                // "system" follows the computer while the window is open, as Trove's pages do.
                platform.ColorValuesChanged += (_, _) => Themes.FollowSystemChange();
            }

            desktop.MainWindow = new MainWindow(home) { DataContext = shell };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
