using Trove.Desktop.Services;

namespace Trove.Desktop.Tests;

internal sealed class FakeProbe(ProbeResult result = ProbeResult.Ready) : ICoraProbe
{
    public ProbeResult Result { get; set; } = result;

    public List<string> Checked { get; } = [];

    public Task<ProbeResult> CheckAsync(string origin, CancellationToken cancellationToken = default)
    {
        Checked.Add(origin);
        return Task.FromResult(Result);
    }
}

/// <summary>A folder of its own for one test, deleted afterwards.</summary>
internal sealed class TempHome : IDisposable
{
    public TempHome() => Directory.CreateDirectory(Home.Root);

    public TroveHome Home { get; } = new(Path.Combine(Path.GetTempPath(), "trove-desktop-tests", Guid.NewGuid().ToString("N")));

    public TroveSettings Settings => new(Home.SettingsFile);

    /// <summary>Writes desktop.json as a window that ran before would have left it.</summary>
    public void Saved(string? coraAddress, bool openedTrove = false, string? theme = null)
    {
        var o = new System.Text.Json.Nodes.JsonObject
        {
            ["coraAddress"] = coraAddress,
            ["openedTrove"] = openedTrove,
        };
        if (theme is not null) o["theme"] = theme;
        File.WriteAllText(Home.SettingsFile, o.ToJsonString());
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Home.Root, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
