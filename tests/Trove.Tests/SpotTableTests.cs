using Trove.Core.Resume;
using Trove.UI.Resume;

namespace Trove.Tests;

public sealed class SpotTableTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    private static ResumePoint Point(string id, decimal value) => new(ResumeKind.Book, id, ResumeUnit.Page, value, At, "phone");

    [Fact]
    public void A_read_fills_in_what_cora_has_and_drops_what_it_doesnt()
    {
        var table = new SpotTable<string>();
        table["gone"] = Point("gone", 3);
        var started = table.StartRead();

        table.Apply(started, new Dictionary<string, ResumePoint> { ["dune"] = Point("dune", 112) });

        Assert.Equal(112m, table.GetValueOrDefault("dune")?.Value);
        Assert.Null(table.GetValueOrDefault("gone"));
    }

    [Fact]
    public void A_change_made_while_the_read_was_on_its_way_stands()
    {
        var table = new SpotTable<string>();
        table["kept"] = Point("kept", 5);
        var started = table.StartRead();
        table["dune"] = Point("dune", 150);
        table.Remove("kept");

        table.Apply(started, new Dictionary<string, ResumePoint> { ["dune"] = Point("dune", 112), ["kept"] = Point("kept", 5) });

        Assert.Equal(150m, table.GetValueOrDefault("dune")?.Value);
        Assert.Null(table.GetValueOrDefault("kept"));
    }
}
