using Trove.Desktop.Services;

namespace Trove.Desktop.Tests;

public sealed class TroveSettingsTests : IDisposable
{
    private readonly TempHome temp = new();

    public void Dispose() => temp.Dispose();

    [Fact]
    public void A_file_that_cant_be_written_still_remembers_for_this_run()
    {
        // A file standing where the folder should be: every write fails.
        var blocker = Path.Combine(temp.Home.Root, "not-a-folder");
        File.WriteAllText(blocker, "");
        var settings = new TroveSettings(Path.Combine(blocker, "desktop.json"));

        settings.ServerAddress = "https://cora.example.ts.net/";
        Assert.NotNull(settings.Save());
        Assert.NotNull(settings.MarkOpened());
        Assert.NotNull(settings.SetTheme("dark"));

        Assert.Equal(new Uri("https://cora.example.ts.net/"), settings.Saved);
        Assert.Equal("https://cora.example.ts.net/", settings.ServerAddress);
        Assert.True(settings.OpenedTrove);
        Assert.Equal("dark", settings.Theme);
    }

    [Fact]
    public void A_new_cora_starts_without_a_saved_copy()
    {
        temp.Saved("https://cora.example.ts.net", openedTrove: true);
        var settings = temp.Settings;
        Assert.True(settings.OpenedTrove);

        settings.ServerAddress = "https://other.example.ts.net/";
        Assert.Null(settings.Save());

        Assert.False(settings.OpenedTrove);
        Assert.False(temp.Settings.OpenedTrove);
        Assert.Equal(new Uri("https://other.example.ts.net/"), temp.Settings.Saved);
    }
}
