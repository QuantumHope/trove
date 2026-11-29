using System.Reactive.Linq;
using Trove.Desktop.Services;
using Trove.Desktop.ViewModels;

namespace Trove.Desktop.Tests;

public sealed class ServerChoiceTests : IDisposable
{
    private readonly TempHome temp = new();
    private readonly FakeProbe probe = new();

    public void Dispose() => temp.Dispose();

    private ShellViewModel Shell() => new(temp.Settings, probe, "0.1.0");

    [Fact]
    public void The_connect_screen_offers_both_coras_then_another_server()
    {
        var shell = Shell();

        Assert.Equal(["Production", "Development", "Another server"], shell.Connect.Choices.Select(c => c.Name));
        Assert.Equal("cora-cortex.tail8adeb6.ts.net", shell.Connect.Choices[0].Description);
    }

    [Fact]
    public Task Nothing_saved_starts_on_production() => Ui.Run(async () =>
    {
        var shell = Shell();
        await shell.StartAsync();

        Assert.Equal("Production", shell.Connect.Choice!.Name);
        Assert.Equal(KnownCoraServers.Production, shell.Connect.AddressText);
        Assert.False(shell.Connect.ShowsAddressBox);
    });

    [Theory]
    [InlineData("https://deep-thought.tail8adeb6.ts.net")]
    [InlineData("HTTPS://DEEP-THOUGHT.tail8adeb6.ts.net/trove/")]
    public void A_saved_development_address_shows_as_development(string saved)
    {
        temp.Saved(saved);

        Assert.Equal("Development", Shell().Connect.Choice!.Name);
    }

    [Fact]
    public void A_saved_address_on_another_port_is_another_server()
    {
        temp.Saved("https://cora-cortex.tail8adeb6.ts.net:8443");

        var shell = Shell();
        Assert.True(shell.Connect.Choice!.IsCustom);
        Assert.True(shell.Connect.ShowsAddressBox);
    }

    [Fact]
    public Task Picking_a_preset_fills_in_its_address() => Ui.Run(async () =>
    {
        var shell = Shell();
        await shell.StartAsync();

        shell.Connect.Choice = shell.Connect.Choices[1];

        Assert.Equal(KnownCoraServers.Development, shell.Connect.AddressText);
    });

    [Fact]
    public Task Picking_another_server_keeps_the_address_to_edit() => Ui.Run(async () =>
    {
        var shell = Shell();
        await shell.StartAsync();

        shell.Connect.Choice = shell.Connect.Choices[^1];

        Assert.True(shell.Connect.ShowsAddressBox);
        Assert.Equal(KnownCoraServers.Production, shell.Connect.AddressText);
    });

    [Fact]
    public Task Typing_a_custom_address_keeps_another_server_picked() => Ui.Run(async () =>
    {
        var shell = Shell();
        await shell.StartAsync();
        shell.Connect.Choice = shell.Connect.Choices[^1];

        // Typed a character at a time, the address passes through a preset's host on its way to the port.
        foreach (var typed in new[] { "cora-cortex.tail8adeb6.ts.net", "cora-cortex.tail8adeb6.ts.net:8443" })
        {
            shell.Connect.AddressText = typed;
            Assert.True(shell.Connect.Choice!.IsCustom);
            Assert.True(shell.Connect.ShowsAddressBox);
        }
    });

    [Fact]
    public Task A_custom_address_that_is_a_preset_shows_as_that_preset_next_time() => Ui.Run(async () =>
    {
        var shell = Shell();
        await shell.StartAsync();
        shell.Connect.Choice = shell.Connect.Choices[^1];
        shell.Connect.AddressText = "deep-thought.tail8adeb6.ts.net";
        await shell.Connect.ConnectCommand.Execute();

        Assert.Equal("Development", Shell().Connect.Choice!.Name);
    });

    [Fact]
    public Task A_preset_without_trove_doesnt_ask_to_check_an_address_it_hides() => Ui.Run(async () =>
    {
        probe.Result = ProbeResult.NoTrove;
        var shell = Shell();
        await shell.StartAsync();

        await shell.Connect.ConnectCommand.Execute();

        Assert.DoesNotContain("Check the address", shell.Connect.ConnectProblem);
        Assert.Contains("Trove module", shell.Connect.ConnectProblem);
    });

    [Fact]
    public Task An_unreachable_preset_doesnt_ask_to_check_an_address_it_hides() => Ui.Run(async () =>
    {
        probe.Result = ProbeResult.Unreachable;
        var shell = Shell();
        await shell.StartAsync();

        await shell.Connect.ConnectCommand.Execute();

        Assert.DoesNotContain("Check the address", shell.Connect.ConnectProblem);
        Assert.Contains("tailnet", shell.Connect.ConnectProblem);
    });

    [Fact]
    public Task Connecting_to_development_saves_its_address() => Ui.Run(async () =>
    {
        var shell = Shell();
        await shell.StartAsync();
        shell.Connect.Choice = shell.Connect.Choices[1];

        await shell.Connect.ConnectCommand.Execute();

        Assert.Equal(new Uri(KnownCoraServers.Development), temp.Settings.Saved);
        Assert.Contains("https://deep-thought.tail8adeb6.ts.net", probe.Checked);
    });
}
