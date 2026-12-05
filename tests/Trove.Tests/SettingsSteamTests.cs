using Microsoft.Extensions.DependencyInjection;
using Trove.Core.Games;
using Trove.Core.Setup;
using Trove.UI.Desktop;
using Trove.UI.Pages;
using Trove.UI.Setup;

namespace Trove.Tests;

public sealed class SettingsSteamTests : BunitContext
{
    private readonly FakeGameLibrary games = new();

    public SettingsSteamTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<ITroveSetup>(new FakeSetup(new SetupStatus(true, true, 1)));
        Services.AddScoped<DesktopShell>();
        Services.AddSingleton<IGameLibrary>(games);
    }

    [Fact]
    public void A_connected_profile_shows_with_its_toggle_sync_and_the_key_in_cora()
    {
        var page = Render<Settings>();

        var steam = page.Find(".trove-steam-settings");
        Assert.Contains("Hope", steam.QuerySelector(".trove-steam-profile")!.TextContent, StringComparison.Ordinal);
        Assert.Contains("A Steam key is set in CORA.", steam.TextContent, StringComparison.Ordinal);
        Assert.True(page.Find(".trove-steam-pull-in").HasAttribute("checked"));
        Assert.Equal("/admin/modules", page.Find(".trove-steam-key").GetAttribute("href"));
    }

    [Fact]
    public void Turning_off_bring_games_onto_the_board_saves_it()
    {
        var page = Render<Settings>();

        page.Find(".trove-steam-pull-in").Change(false);

        Assert.False(games.Preferences.Single());
        Assert.Contains("stay on the shelf", page.Find(".trove-steam-settings [role=status]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void A_pull_in_change_that_didnt_save_puts_the_box_back()
    {
        games.PreferencesFailure = "CORA is restarting.";
        var page = Render<Settings>();

        page.Find(".trove-steam-pull-in").Change(false);

        Assert.False(games.Preferences.Single());
        Assert.True(page.Find(".trove-steam-pull-in").HasAttribute("checked"));
        Assert.Contains("CORA is restarting.", page.Find(".trove-steam-settings [role=alert]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void The_key_link_stays_for_an_admin_after_a_change_or_a_sync()
    {
        var page = Render<Settings>();

        page.Find(".trove-steam-pull-in").Change(false);
        Assert.NotNull(page.Find(".trove-steam-key"));

        page.Find(".trove-steam-settings .trove-steam-sync").Click();
        Assert.NotNull(page.Find(".trove-steam-key"));
    }

    [Fact]
    public void Sync_now_says_what_steam_brought()
    {
        var page = Render<Settings>();

        page.Find(".trove-steam-settings .trove-steam-sync").Click();

        Assert.Equal(1, games.Syncs);
        Assert.Contains("2 new games", page.Find(".trove-steam-settings .trove-form-ok").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Disconnecting_asks_first_and_then_offers_to_connect_again()
    {
        var page = Render<Settings>();

        page.Find(".trove-steam-disconnect").Click();
        Assert.Equal(0, games.Disconnects);
        Assert.Contains("The games on your board stay", page.Find(".trove-confirm").TextContent, StringComparison.Ordinal);

        page.Find(".trove-steam-disconnect-confirm").Click();

        Assert.Equal(1, games.Disconnects);
        Assert.NotNull(page.Find("#steam-profile"));
    }

    [Fact]
    public void Changing_the_profile_opens_the_connect_form_with_cancel()
    {
        var page = Render<Settings>();

        page.Find(".trove-steam-change").Click();
        page.Find(".trove-steam-connect .is-quiet").Click();

        Assert.Empty(page.FindAll(".trove-steam-connect"));
        Assert.NotNull(page.Find(".trove-steam-profile"));
    }

    [Fact]
    public void Without_a_key_and_without_admin_it_says_who_adds_one()
    {
        games.Disconnect();
        games.Status = games.Status with { KeySet = false, CanSetKey = false };
        var page = Render<Settings>();

        Assert.Contains("CORA's admin adds it", page.Find(".trove-steam-settings").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll(".trove-steam-key"));
        Assert.True(page.Find(".trove-steam-connect-submit").HasAttribute("disabled"));
    }
}
