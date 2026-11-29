using System.Reactive.Linq;
using Trove.Desktop.Services;
using Trove.Desktop.ViewModels;

namespace Trove.Desktop.Tests;

public sealed class ShellTests : IDisposable
{
    private const string Cora = "https://cora.example.ts.net";
    private readonly TempHome temp = new();
    private readonly FakeProbe probe = new();

    public void Dispose() => temp.Dispose();

    private ShellViewModel Shell() => new(temp.Settings, probe, "0.1.0");

    [Fact]
    public Task First_start_asks_for_coras_address_with_nothing_to_cancel() => Ui.Run(async () =>
    {
        var shell = Shell();

        await shell.StartAsync();

        Assert.True(shell.Connect.ShowsConnect);
        Assert.False(shell.Connect.CanCancel);
        Assert.Equal("Connect to CORA", shell.Connect.ConnectTitle);
        Assert.Equal(ShellViewModel.Intro, shell.Connect.ConnectIntro);
        Assert.Empty(probe.Checked);
    });

    [Fact]
    public Task Connecting_checks_the_address_saves_it_and_opens_trove() => Ui.Run(async () =>
    {
        var shell = Shell();
        await shell.StartAsync();

        shell.Connect.Choice = shell.Connect.Choices[^1];
        shell.Connect.AddressText = "cora.example.ts.net";
        await shell.Connect.ConnectCommand.Execute();

        Assert.Equal([Cora], probe.Checked);
        Assert.True(shell.Connect.ShowsMain);
        Assert.Equal(new Uri(Cora + "/trove/"), shell.TrovePage);
        Assert.Equal(1, shell.PageLoads);
        Assert.Equal(new Uri(Cora + "/"), temp.Settings.Saved);
        // Written as the older window wrote it, so it can still read the file.
        Assert.Contains($"\"coraAddress\": \"{Cora}\"", File.ReadAllText(temp.Home.SettingsFile));
    });

    [Fact]
    public Task A_typo_is_caught_before_anything_is_checked() => Ui.Run(async () =>
    {
        var shell = Shell();
        await shell.StartAsync();

        shell.Connect.Choice = shell.Connect.Choices[^1];
        shell.Connect.AddressText = "ftp://cora";
        await shell.Connect.ConnectCommand.Execute();

        Assert.Equal("That doesn't look like a server address. It's usually like cora.your-tailnet.ts.net.", shell.Connect.ConnectProblem);
        Assert.Empty(probe.Checked);

        shell.Connect.AddressText = "cora.example.ts.net";
        Assert.Null(shell.Connect.ConnectProblem);
    });

    [Theory]
    [InlineData(ProbeResult.Unreachable, "Couldn't reach cora.example.ts.net, and this window has no saved copy of Trove from there yet. Check that this computer is on your tailnet and that CORA is running.")]
    [InlineData(ProbeResult.NoTrove, "cora.example.ts.net answered, but it doesn't serve Trove. Check the address, and that the Trove module is on in CORA.")]
    public Task An_address_that_doesnt_work_stays_on_the_connect_screen_and_says_why(ProbeResult result, string problem) => Ui.Run(async () =>
    {
        probe.Result = result;
        var shell = Shell();
        await shell.StartAsync();

        shell.Connect.Choice = shell.Connect.Choices[^1];
        shell.Connect.AddressText = Cora;
        await shell.Connect.ConnectCommand.Execute();

        Assert.True(shell.Connect.ShowsConnect);
        Assert.Equal(problem, shell.Connect.ConnectProblem);
        Assert.Null(temp.Settings.Saved);
    });

    [Fact]
    public Task A_saved_address_opens_trove_straight_away() => Ui.Run(async () =>
    {
        temp.Saved(Cora);
        var shell = Shell();

        await shell.StartAsync();

        Assert.True(shell.Connect.ShowsMain);
        Assert.Equal(1, shell.PageLoads);
    });

    [Fact]
    public Task Offline_with_a_saved_copy_still_opens_trove_for_the_service_worker_to_answer() => Ui.Run(async () =>
    {
        temp.Saved(Cora, openedTrove: true);
        probe.Result = ProbeResult.Unreachable;
        var shell = Shell();

        await shell.StartAsync();

        Assert.True(shell.Connect.ShowsMain);
        Assert.True(shell.Connect.Session!.FromSavedCopy);
    });

    [Fact]
    public Task Offline_before_trove_ever_opened_here_explains_and_can_try_again() => Ui.Run(async () =>
    {
        temp.Saved(Cora);
        probe.Result = ProbeResult.Unreachable;
        var shell = Shell();

        await shell.StartAsync();

        Assert.True(shell.Connect.ShowsOffline);
        Assert.Equal("CORA isn't answering", shell.Connect.OfflineTitle);
        Assert.Contains("no saved copy of Trove from there yet", shell.Connect.OfflineText);

        probe.Result = ProbeResult.Ready;
        await shell.Connect.RetryCommand.Execute();

        Assert.True(shell.Connect.ShowsMain);
        Assert.Equal(1, shell.PageLoads);
    });

    [Fact]
    public Task A_saved_address_that_doesnt_serve_trove_asks_for_another() => Ui.Run(async () =>
    {
        temp.Saved(Cora);
        probe.Result = ProbeResult.NoTrove;
        var shell = Shell();

        await shell.StartAsync();

        Assert.True(shell.Connect.ShowsConnect);
        Assert.Contains("doesn't serve Trove", shell.Connect.ConnectProblem);
    });

    [Fact]
    public Task Trove_loading_once_means_a_saved_copy_from_then_on() => Ui.Run(async () =>
    {
        temp.Saved(Cora);
        var shell = Shell();
        await shell.StartAsync();

        await shell.OnNavigatedAsync(new Uri(Cora + "/trove/"), succeeded: true, savedForOffline: true);

        Assert.True(temp.Settings.OpenedTrove);
    });

    [Fact]
    public Task The_first_load_before_trove_saves_anything_isnt_a_saved_copy() => Ui.Run(async () =>
    {
        temp.Saved(Cora);
        var shell = Shell();
        await shell.StartAsync();

        await shell.OnNavigatedAsync(new Uri(Cora + "/trove/"), succeeded: true, savedForOffline: false);

        Assert.False(temp.Settings.OpenedTrove);
    });

    [Fact]
    public Task Coras_sign_in_happens_in_the_window() => Ui.Run(async () =>
    {
        temp.Saved(Cora, openedTrove: true);
        var shell = Shell();
        await shell.StartAsync();

        Assert.Equal(NavigationChoice.Load, shell.OnNavigating(new Uri(Cora + "/signin?returnUrl=%2Ftrove%2F")));
        Assert.Equal(NavigationChoice.Load, shell.OnNavigating(new Uri(Cora + "/signin-oidc")));
        Assert.Equal(NavigationChoice.Load, shell.OnNavigating(new Uri("https://accounts.google.com/o/oauth2/v2/auth")));
    });

    [Fact]
    public Task Trove_failing_to_load_shows_the_offline_screen() => Ui.Run(async () =>
    {
        temp.Saved(Cora, openedTrove: true);
        var shell = Shell();
        await shell.StartAsync();

        probe.Result = ProbeResult.Unreachable;
        await shell.OnNavigatedAsync(new Uri(Cora + "/trove/"), succeeded: false, savedForOffline: false);

        Assert.True(shell.Connect.ShowsOffline);
        Assert.Contains("the copy this window saved couldn't be opened either", shell.Connect.OfflineText);

        probe.Result = ProbeResult.Ready;
        await shell.Connect.RetryCommand.Execute();
        Assert.True(shell.Connect.ShowsMain);
        Assert.Equal(2, shell.PageLoads);
    });

    [Fact]
    public Task A_load_cut_short_while_cora_answers_leaves_trove_alone() => Ui.Run(async () =>
    {
        temp.Saved(Cora, openedTrove: true);
        var shell = Shell();
        await shell.StartAsync();

        await shell.OnNavigatedAsync(new Uri(Cora + "/trove/"), succeeded: false, savedForOffline: false);

        Assert.True(shell.Connect.ShowsMain);
    });

    [Fact]
    public Task Only_troves_own_loads_count_as_trove_loads() => Ui.Run(async () =>
    {
        temp.Saved(Cora, openedTrove: true);
        var shell = Shell();
        await shell.StartAsync();

        Assert.True(shell.IsTroveLoad(new Uri(Cora + "/trove/settings")));
        Assert.False(shell.IsTroveLoad(new Uri(Cora + "/admin/modules")));
        Assert.False(shell.IsTroveLoad(new Uri("https://www.youtube.com/embed/abc")));
    });

    [Fact]
    public Task A_frame_failing_to_load_leaves_trove_alone() => Ui.Run(async () =>
    {
        temp.Saved(Cora, openedTrove: true);
        var shell = Shell();
        await shell.StartAsync();
        probe.Result = ProbeResult.Unreachable;

        await shell.OnNavigatedAsync(new Uri("https://blog.example.com/post"), succeeded: false, savedForOffline: false);

        Assert.True(shell.Connect.ShowsMain);
    });

    [Fact]
    public Task Change_address_from_troves_settings_opens_the_connect_screen_and_cancel_goes_back() => Ui.Run(async () =>
    {
        temp.Saved(Cora, openedTrove: true);
        var shell = Shell();
        await shell.StartAsync();

        Assert.Equal(NavigationChoice.Load, shell.OnNavigating(new Uri(Cora + "/trove/settings")));
        Assert.Equal(NavigationChoice.ShowConnect, shell.OnNavigating(new Uri(Cora + ShellRoutes.ChangeAddress)));

        Assert.True(shell.Connect.ShowsConnect);
        Assert.True(shell.Connect.CanCancel);
        Assert.Equal("Change server", shell.Connect.ConnectTitle);
        Assert.Equal(Cora + "/", shell.Connect.AddressText);

        await shell.Connect.CancelCommand.Execute();

        // Trove is shown again as it was, without loading it again.
        Assert.True(shell.Connect.ShowsMain);
        Assert.Equal(1, shell.PageLoads);
    });

    [Fact]
    public Task Cancel_after_offline_goes_back_to_the_offline_screen_and_try_again_loads_trove() => Ui.Run(async () =>
    {
        temp.Saved(Cora, openedTrove: true);
        var shell = Shell();
        await shell.StartAsync();
        probe.Result = ProbeResult.Unreachable;
        await shell.OnNavigatedAsync(new Uri(Cora + "/trove/"), succeeded: false, savedForOffline: false);

        await shell.Connect.ChangeServerCommand.Execute();
        await shell.Connect.CancelCommand.Execute();
        Assert.True(shell.Connect.ShowsOffline);
        Assert.Equal(1, shell.PageLoads);

        probe.Result = ProbeResult.Ready;
        await shell.Connect.RetryCommand.Execute();
        Assert.True(shell.Connect.ShowsMain);
        Assert.Equal(2, shell.PageLoads);
    });

    [Theory]
    [InlineData("/admin/modules")]
    [InlineData("/admin/feeds")]
    [InlineData("/admin/changesets/abc")]
    [InlineData("/")]
    public Task Coras_own_pages_open_in_the_computers_browser(string path) => Ui.Run(async () =>
    {
        temp.Saved(Cora, openedTrove: true);
        var shell = Shell();
        await shell.StartAsync();

        Assert.Equal(NavigationChoice.OpenInBrowser, shell.OnNavigating(new Uri(Cora + path)));
        Assert.True(shell.Connect.ShowsMain);
    });

    [Theory]
    [InlineData("/trove/")]
    [InlineData("/trove")]
    [InlineData("/trove/library/articles")]
    [InlineData("https://www.youtube.com/embed/abc")]
    [InlineData("https://example.com/an-article")]
    [InlineData("about:blank")]
    public Task Trove_and_its_frames_stay_in_the_window(string target) => Ui.Run(async () =>
    {
        temp.Saved(Cora, openedTrove: true);
        var shell = Shell();
        await shell.StartAsync();
        var uri = target.StartsWith('/') ? new Uri(Cora + target) : new Uri(target);

        Assert.Equal(NavigationChoice.Load, shell.OnNavigating(uri));
    });

    [Fact]
    public Task A_new_cora_starts_without_a_saved_copy() => Ui.Run(async () =>
    {
        temp.Saved(Cora, openedTrove: true);
        var shell = Shell();
        await shell.StartAsync();
        shell.OnNavigating(new Uri(Cora + ShellRoutes.ChangeAddress));

        shell.Connect.Choice = shell.Connect.Choices[^1];
        shell.Connect.AddressText = "https://other.example.ts.net";
        await shell.Connect.ConnectCommand.Execute();

        Assert.Equal(new Uri("https://other.example.ts.net/"), temp.Settings.Saved);
        Assert.False(temp.Settings.OpenedTrove);
        Assert.Equal(new Uri("https://other.example.ts.net/trove/"), shell.TrovePage);
    });

    [Fact]
    public Task Reconnecting_to_the_same_cora_keeps_its_saved_copy() => Ui.Run(async () =>
    {
        temp.Saved(Cora, openedTrove: true);
        var shell = Shell();
        await shell.StartAsync();
        shell.OnNavigating(new Uri(Cora + ShellRoutes.ChangeAddress));

        await shell.Connect.ConnectCommand.Execute();

        Assert.True(temp.Settings.OpenedTrove);
    });

    [Fact]
    public Task The_pages_theme_is_remembered_for_the_windows_own_screens() => Ui.Run(async () =>
    {
        temp.Saved(Cora);
        var shell = Shell();

        await shell.OnThemeReportedAsync("wopr");

        Assert.Equal("wopr", shell.Theme);
        Assert.Equal("wopr", temp.Settings.Theme);
        Assert.Equal(new Uri(Cora + "/"), temp.Settings.Saved);
    });
}
