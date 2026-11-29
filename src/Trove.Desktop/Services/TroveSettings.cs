using MattEland.HopeLab.Avalonia.Connect;
using MattEland.HopeLab.Common;

namespace Trove.Desktop.Services;

/// <summary>
/// What the window remembers between starts, in desktop.json: CORA's address, Trove's theme as the page last reported
/// it ("system" or a theme id), and whether Trove has loaded from that CORA here, so its service worker holds a saved
/// copy. The file is read once at start and the window keeps its own copy, so a write that fails only means asking
/// again next start. Each write keeps the keys it doesn't change, so an older and a newer window can share the folder.
/// </summary>
public sealed class TroveSettings : IServerAddressStore
{
    private const string AddressKey = "coraAddress";
    private const string ThemeKey = "theme";
    private const string OpenedKey = "openedTrove";

    private readonly SettingsFile file;
    private string? pendingAddress;
    private Uri? saved;
    private string theme;
    private bool openedTrove;

    public TroveSettings(SettingsFile file)
    {
        this.file = file;
        saved = MattEland.HopeLab.Common.ServerAddress.Parse(file.GetString(AddressKey));
        theme = file.GetString(ThemeKey) is { Length: > 0 } read ? read : "system";
        openedTrove = file.GetBool(OpenedKey);
    }

    public TroveSettings(string path) : this(new SettingsFile(path))
    {
    }

    public string Path => file.Path;

    /// <summary>CORA's origin with a trailing slash, or null until the first connect or when the saved one isn't usable.</summary>
    public string? ServerAddress
    {
        get => pendingAddress ?? saved?.ToString();
        set => pendingAddress = value;
    }

    /// <summary>The CORA this window uses, as last saved (or meant to be, if the write failed).</summary>
    public Uri? Saved => saved;

    /// <summary>Trove's theme as the page last reported it.</summary>
    public string Theme => theme;

    /// <summary>True once Trove has loaded from the saved CORA in this window.</summary>
    public bool OpenedTrove => openedTrove;

    /// <summary>
    /// Writes the address. A different CORA starts without a saved copy: the old one's is still in the web view's
    /// storage, but it isn't this CORA's board.
    /// </summary>
    public string? Save()
    {
        if (pendingAddress is null) return null;
        var next = MattEland.HopeLab.Common.ServerAddress.Parse(pendingAddress);
        var changed = !MattEland.HopeLab.Common.ServerAddress.SameOrigin(next, saved);
        pendingAddress = null;
        saved = next;
        if (changed) openedTrove = false;
        return file.Write(o =>
        {
            o[AddressKey] = next?.GetLeftPart(UriPartial.Authority);
            if (changed) o[OpenedKey] = false;
        });
    }

    public string? SetTheme(string value)
    {
        theme = value;
        return file.SetString(ThemeKey, value);
    }

    public string? MarkOpened()
    {
        openedTrove = true;
        return file.SetBool(OpenedKey, true);
    }
}
