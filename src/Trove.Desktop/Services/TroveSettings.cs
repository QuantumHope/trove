using MattEland.HopeLab.Avalonia.Connect;
using MattEland.HopeLab.Common;

namespace Trove.Desktop.Services;

/// <summary>
/// What the window remembers between starts, in desktop.json: CORA's address, Trove's theme as the page last reported
/// it ("system" or a theme id), and whether Trove has loaded from that CORA here, so its service worker holds a saved
/// copy. Each write keeps the keys it doesn't change, so an older and a newer window can share the folder.
/// </summary>
public sealed class TroveSettings(SettingsFile file) : IServerAddressStore
{
    private const string AddressKey = "coraAddress";
    private const string ThemeKey = "theme";
    private const string OpenedKey = "openedTrove";

    private string? pendingAddress;

    public TroveSettings(string path) : this(new SettingsFile(path))
    {
    }

    public string Path => file.Path;

    /// <summary>CORA's origin with a trailing slash, or null until the first connect or when the saved one isn't usable.</summary>
    public string? ServerAddress
    {
        get => pendingAddress ?? Saved?.ToString();
        set => pendingAddress = value;
    }

    /// <summary>The saved CORA, as written to the file.</summary>
    public Uri? Saved => MattEland.HopeLab.Common.ServerAddress.Parse(file.GetString(AddressKey));

    /// <summary>Trove's theme as the page last reported it.</summary>
    public string Theme => file.GetString(ThemeKey) is { Length: > 0 } theme ? theme : "system";

    /// <summary>True once Trove has loaded from the saved CORA in this window.</summary>
    public bool OpenedTrove => file.GetBool(OpenedKey);

    /// <summary>
    /// Writes the address. A different CORA starts without a saved copy: the old one's is still in the web view's
    /// storage, but it isn't this CORA's board.
    /// </summary>
    public string? Save()
    {
        if (pendingAddress is null) return null;
        var next = MattEland.HopeLab.Common.ServerAddress.Parse(pendingAddress);
        var changed = !MattEland.HopeLab.Common.ServerAddress.SameOrigin(next, Saved);
        pendingAddress = null;
        return file.Write(o =>
        {
            o[AddressKey] = next?.GetLeftPart(UriPartial.Authority);
            if (changed) o[OpenedKey] = false;
        });
    }

    public string? SetTheme(string theme) => file.SetString(ThemeKey, theme);

    public string? MarkOpened() => file.SetBool(OpenedKey, true);
}
