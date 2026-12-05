using Microsoft.Extensions.DependencyInjection;
using Trove.Core.Games;
using Trove.UI.Pages;

namespace Trove.Tests;

public sealed class SourcesPageTests : BunitContext
{
    private readonly FakeGameLibrary games = new();

    public SourcesPageTests()
    {
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<IGameLibrary>(games);
    }

    [Fact]
    public void Each_set_up_source_links_by_its_own_name()
    {
        var page = Render<Sources>();

        var links = page.FindAll("a.trove-pill").ToDictionary(a => a.GetAttribute("href")!, a => a.TextContent.Trim());

        Assert.Equal("Full playthroughs", links["library/youtube"]);
        Assert.Equal("Reading list", links["library/articles"]);
        Assert.Equal("Steam shelf", links["library/games/steam"]);
        Assert.Contains("from Hope", page.Find("[data-source=Steam]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Steam_says_what_it_needs_next()
    {
        games.Disconnect();
        Assert.Equal("Connect", Render<Sources>().Find("[data-source=Steam] a.trove-pill").TextContent.Trim());

        games.Status = games.Status with { KeySet = false };
        var noKey = Render<Sources>().Find("[data-source=Steam] a.trove-pill");
        Assert.Equal("/admin/modules", noKey.GetAttribute("href"));

        games.Status = games.Status with { CanSetKey = false };
        Assert.Equal("Needs a key", Render<Sources>().Find("[data-source=Steam] .trove-pill").TextContent.Trim());
    }
}
