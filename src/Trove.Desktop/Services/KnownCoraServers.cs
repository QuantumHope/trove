using MattEland.HopeLab.Avalonia.Connect;

namespace Trove.Desktop.Services;

/// <summary>
/// The two CORAs on the tailnet, offered on the connect screen so neither has to be typed. Anything else is still one
/// "Another server" away.
/// </summary>
public static class KnownCoraServers
{
    public const string Production = "https://cora-cortex.tail8adeb6.ts.net/";

    public const string Development = "https://deep-thought.tail8adeb6.ts.net/";

    public static IReadOnlyList<ServerPreset> Presets { get; } =
    [
        new("Production", new Uri(Production), new Uri(Production).Host),
        new("Development", new Uri(Development), new Uri(Development).Host),
    ];
}
