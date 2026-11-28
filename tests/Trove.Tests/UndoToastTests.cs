using Microsoft.Extensions.DependencyInjection;
using Trove.UI.Board;

namespace Trove.Tests;

public sealed class UndoToastTests : BunitContext
{
    public UndoToastTests() => Services.AddSingleton(TimeProvider.System);

    [Fact]
    public void A_newer_note_that_arrives_during_an_undo_stays()
    {
        var gate = new TaskCompletionSource();
        var closed = 0;
        var first = new Notice("Moved A to Done", Undo: () => gate.Task);
        var toast = Render<UndoToast>(p => p.Add(t => t.Notice, first).Add(t => t.OnClosed, () => closed++));

        toast.Find(".trove-undo button.trove-undo-action").Click();
        toast.Render(p => p.Add(t => t.Notice, new Notice("Skipped B", Undo: () => Task.CompletedTask)));
        gate.SetResult();

        toast.WaitForAssertion(() => Assert.Contains("Skipped B", toast.Find(".trove-undo").TextContent, StringComparison.Ordinal));
        Assert.Equal(0, closed);
    }

    [Fact]
    public void The_live_region_is_on_the_page_before_any_note()
    {
        var toast = Render<UndoToast>(p => p.Add(t => t.Notice, (Notice?)null));

        Assert.Equal("status", toast.Find(".trove-undo-slot").GetAttribute("role"));
    }
}
