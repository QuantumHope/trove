using Trove.Desktop.Services;

namespace Trove.Desktop.Tests;

public sealed class AddressTests
{
    [Fact]
    public void Trove_opens_at_trove_on_that_cora() =>
        Assert.Equal("https://cora.example.ts.net/trove/", ShellRoutes.TrovePage(new Uri("https://cora.example.ts.net/")).ToString());

    [Theory]
    [InlineData("https://cora.example.ts.net/trove/desktop/change-cora-address", true)]
    [InlineData("https://cora.example.ts.net/trove/desktop/change-cora-address/", true)]
    [InlineData("https://cora.example.ts.net/trove/settings", false)]
    [InlineData("https://www.youtube.com/embed/abc", false)]
    [InlineData("https://other.example.com/trove/desktop/change-cora-address", false)]
    public void The_change_address_link_is_the_windows_own(string uri, bool caught) =>
        Assert.Equal(caught, ShellRoutes.IsChangeAddress(new Uri(uri), "https://cora.example.ts.net"));

    [Theory]
    [InlineData("https://cora.example.ts.net/admin/modules", true)]
    [InlineData("https://cora.example.ts.net/trovesomething", true)]
    [InlineData("https://cora.example.ts.net/trove/", false)]
    [InlineData("https://CORA.example.ts.net/Trove/read/1", false)]
    [InlineData("https://other.example.ts.net/admin/modules", false)]
    [InlineData("http://cora.example.ts.net/admin/modules", false)]
    [InlineData("https://cora.example.ts.net/signin?returnUrl=%2Ftrove%2F", false)]
    [InlineData("https://cora.example.ts.net/signin-oidc", false)]
    [InlineData("https://cora.example.ts.net/signout", false)]
    [InlineData("https://cora.example.ts.net/auth/error?error=denied", false)]
    [InlineData("https://cora.example.ts.net/signinsomething", true)]
    public void Coras_own_pages_are_everything_on_cora_outside_trove(string uri, bool cora) =>
        Assert.Equal(cora, ShellRoutes.IsCoraPage(new Uri(uri), "https://cora.example.ts.net"));

    [Fact]
    public void The_path_matches_trove_ui_s_link()
    {
        // Trove.UI's Settings loads "desktop/change-cora-address" under the app's /trove/ base.
        Assert.Equal("/trove/desktop/change-cora-address", ShellRoutes.ChangeAddress);
    }

    [Theory]
    [InlineData("Mozilla/5.0 (X11) AppleWebKit/605", "Mozilla/5.0 (X11) AppleWebKit/605 TroveDesktop/0.1.0")]
    [InlineData("Mozilla/5.0 TroveDesktop/0.1.0", "Mozilla/5.0 TroveDesktop/0.1.0")]
    [InlineData(null, null)]
    [InlineData("  ", null)]
    public void The_user_agent_gets_the_token_once(string? agent, string? expected) =>
        Assert.Equal(expected, ShellRoutes.WithToken(agent, "0.1.0"));

    [Fact]
    public void Settings_survive_a_restart_and_keep_keys_they_dont_know()
    {
        using var temp = new TempHome();
        File.WriteAllText(temp.Home.SettingsFile, """{ "window": { "width": 900 } }""");

        var settings = temp.Settings;
        settings.ServerAddress = "https://cora.example.ts.net/";
        Assert.Null(settings.Save());
        settings.SetTheme("wopr");
        settings.MarkOpened();

        var again = temp.Settings;
        Assert.Equal(new Uri("https://cora.example.ts.net/"), again.Saved);
        Assert.Equal("wopr", again.Theme);
        Assert.True(again.OpenedTrove);
        Assert.Contains("\"width\": 900", File.ReadAllText(temp.Home.SettingsFile));
    }

    [Fact]
    public void An_unreadable_settings_file_reads_as_a_first_start()
    {
        using var temp = new TempHome();
        File.WriteAllText(temp.Home.SettingsFile, "{ not json");

        var settings = temp.Settings;
        Assert.Null(settings.Saved);
        Assert.Null(settings.ServerAddress);
        Assert.Equal("system", settings.Theme);
        Assert.False(settings.OpenedTrove);
    }

    [Fact]
    public void Trove_home_moves_with_trove_home_variable()
    {
        var before = Environment.GetEnvironmentVariable(TroveHome.Variable);
        try
        {
            var folder = Path.Combine(Path.GetTempPath(), "trove-elsewhere");
            Environment.SetEnvironmentVariable(TroveHome.Variable, folder);
            Assert.Equal(Path.Combine(folder, "desktop.json"), TroveHome.ForUser().SettingsFile);
        }
        finally
        {
            Environment.SetEnvironmentVariable(TroveHome.Variable, before);
        }
    }
}
