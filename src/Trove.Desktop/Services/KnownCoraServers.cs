namespace Trove.Desktop.Services;

/// <summary>Which CORA the connect screen points at.</summary>
public enum CoraServerChoice
{
    /// <summary>The CORA everyday Trove lives in.</summary>
    Production,

    /// <summary>The CORA new work is tried on first.</summary>
    Development,

    /// <summary>Any other address, typed in.</summary>
    Custom,
}

/// <summary>
/// The two CORAs on the tailnet, offered on the connect screen so neither has to be typed. Anything else is still
/// one Custom address away.
/// </summary>
public static class KnownCoraServers
{
    public const string Production = "https://cora-cortex.tail8adeb6.ts.net";

    public const string Development = "https://deep-thought.tail8adeb6.ts.net";

    /// <summary>The address a preset fills in; null for Custom, which is whatever is typed.</summary>
    public static string? OriginOf(CoraServerChoice choice) => choice switch
    {
        CoraServerChoice.Production => Production,
        CoraServerChoice.Development => Development,
        _ => null,
    };

    /// <summary>Which choice an address is: a preset when it is that CORA's origin, however it was typed, else Custom.</summary>
    public static CoraServerChoice ChoiceFor(string? address)
    {
        if (!CoraAddress.TryParse(address, out var origin, out _))
        {
            return CoraServerChoice.Custom;
        }

        if (string.Equals(origin, Production, StringComparison.OrdinalIgnoreCase))
        {
            return CoraServerChoice.Production;
        }

        return string.Equals(origin, Development, StringComparison.OrdinalIgnoreCase)
            ? CoraServerChoice.Development
            : CoraServerChoice.Custom;
    }
}
