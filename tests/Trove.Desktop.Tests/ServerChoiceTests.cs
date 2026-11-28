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

    [Theory]
    [InlineData("https://cora-cortex.tail8adeb6.ts.net", CoraServerChoice.Production)]
    [InlineData("cora-cortex.tail8adeb6.ts.net", CoraServerChoice.Production)]
    [InlineData("HTTPS://CORA-CORTEX.tail8adeb6.ts.net/trove/", CoraServerChoice.Production)]
    [InlineData("https://deep-thought.tail8adeb6.ts.net", CoraServerChoice.Development)]
    [InlineData("deep-thought.tail8adeb6.ts.net/trove", CoraServerChoice.Development)]
    [InlineData("http://localhost:5173", CoraServerChoice.Custom)]
    [InlineData("https://cora-cortex.tail8adeb6.ts.net:8443", CoraServerChoice.Custom)]
    [InlineData("", CoraServerChoice.Custom)]
    public void An_address_is_the_preset_it_names(string address, CoraServerChoice choice) =>
        Assert.Equal(choice, KnownCoraServers.ChoiceFor(address));

    [Fact]
    public Task Nothing_saved_starts_on_production() => Ui.Run(async () =>
    {
        var shell = Shell();
        await shell.StartAsync();

        Assert.True(shell.UsesProduction);
        Assert.Equal(KnownCoraServers.Production, shell.AddressText);
    });

    [Fact]
    public Task A_saved_development_address_shows_as_development() => Ui.Run(async () =>
    {
        await temp.Settings.SaveAsync(new DesktopPreferences(CoraAddress: KnownCoraServers.Development));
        var shell = Shell();

        Assert.True(shell.UsesDevelopment);
        Assert.False(shell.UsesProduction);
        Assert.False(shell.UsesCustom);
    });

    [Fact]
    public Task Picking_a_preset_fills_in_its_address() => Ui.Run(async () =>
    {
        var shell = Shell();
        await shell.StartAsync();

        shell.UsesDevelopment = true;

        Assert.Equal(KnownCoraServers.Development, shell.AddressText);
        Assert.True(shell.UsesDevelopment);
        Assert.False(shell.UsesProduction);
    });

    [Fact]
    public Task Picking_custom_keeps_the_address_to_edit() => Ui.Run(async () =>
    {
        var shell = Shell();
        await shell.StartAsync();

        shell.UsesCustom = true;

        Assert.True(shell.UsesCustom);
        Assert.Equal(KnownCoraServers.Production, shell.AddressText);
    });

    [Fact]
    public Task Typing_a_custom_address_keeps_custom_picked() => Ui.Run(async () =>
    {
        var shell = Shell();
        await shell.StartAsync();
        shell.UsesCustom = true;

        // Typed a character at a time, the address passes through a preset's host on its way to the port.
        foreach (var typed in new[] { "cora-cortex.tail8adeb6.ts.net", "cora-cortex.tail8adeb6.ts.net:8443" })
        {
            shell.AddressText = typed;
            Assert.True(shell.UsesCustom);
        }
    });

    [Fact]
    public Task A_custom_address_that_is_a_preset_shows_as_that_preset_next_time() => Ui.Run(async () =>
    {
        var shell = Shell();
        await shell.StartAsync();
        shell.UsesCustom = true;
        shell.AddressText = "deep-thought.tail8adeb6.ts.net";
        await shell.ConnectCommand.Execute();

        Assert.True(Shell().UsesDevelopment);
    });

    [Fact]
    public Task An_unreachable_preset_doesnt_ask_to_check_an_address_it_hides() => Ui.Run(async () =>
    {
        probe.Result = ProbeResult.Unreachable;
        var shell = Shell();
        await shell.StartAsync();

        await shell.ConnectCommand.Execute();

        Assert.DoesNotContain("Check the address", shell.ConnectProblem);
        Assert.Contains("tailnet", shell.ConnectProblem);
    });

    [Fact]
    public Task Connecting_to_development_saves_its_address() => Ui.Run(async () =>
    {
        var shell = Shell();
        await shell.StartAsync();
        shell.UsesDevelopment = true;

        await shell.ConnectCommand.Execute();

        Assert.Equal(KnownCoraServers.Development, temp.Settings.Load().CoraAddress);
        Assert.Contains(KnownCoraServers.Development, probe.Checked);
    });
}
