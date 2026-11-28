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
    public Task Picking_custom_clears_a_preset_and_keeps_what_was_typed() => Ui.Run(async () =>
    {
        var shell = Shell();
        await shell.StartAsync();

        shell.UsesCustom = true;
        Assert.Equal("", shell.AddressText);
        Assert.True(shell.UsesCustom);

        shell.AddressText = "http://localhost:5173";
        shell.UsesCustom = true;
        Assert.Equal("http://localhost:5173", shell.AddressText);
    });

    [Fact]
    public Task Typing_a_presets_address_selects_that_preset() => Ui.Run(async () =>
    {
        var shell = Shell();
        await shell.StartAsync();
        shell.UsesCustom = true;

        shell.AddressText = "deep-thought.tail8adeb6.ts.net";

        Assert.True(shell.UsesDevelopment);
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
