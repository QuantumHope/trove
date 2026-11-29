namespace Trove.Desktop.Services;

/// <summary>
/// The addresses the window treats as its own. Trove's Settings page links to <see cref="ChangeAddress"/> when it's
/// inside the window (Trove.UI's DesktopShell.ChangeAddressPath); the window catches that link and shows its connect
/// screen instead of loading it.
/// </summary>
public static class ShellRoutes
{
    public const string ChangeAddress = "/trove/desktop/change-cora-address";

    /// <summary>CORA's origin as the checks here compare it: scheme, host and port, with no trailing slash.</summary>
    public static string OriginOf(Uri origin) => origin.GetLeftPart(UriPartial.Authority);

    /// <summary>Trove's page on that CORA.</summary>
    public static Uri TrovePage(Uri origin) => new(OriginOf(origin) + "/trove/");

    /// <summary>The product token the window adds to its user agent, so the page knows it's inside the window.</summary>
    public static string UserAgentToken(string version) => $"TroveDesktop/{version}";

    public static bool IsChangeAddress(Uri? uri, string origin) =>
        OnCora(uri, origin) && uri!.AbsolutePath.TrimEnd('/').Equals(ChangeAddress, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a page is Trove itself on this CORA, the page a failed load should be judged by.</summary>
    public static bool IsTrove(Uri? uri, string origin) => OnCora(uri, origin) && IsTrovePath(uri!.AbsolutePath);

    /// <summary>
    /// Whether a page is one of CORA's own (Admin → Modules, Feeds, a library document): same address as CORA, outside
    /// /trove. The window sends these to the computer's browser, since inside the window there'd be no way back to Trove.
    /// Trove's reader and video frames load other sites, so a frame never matches this. CORA's sign-in pages are the
    /// exception: the window keeps its own sign-in, so those load in the window.
    /// </summary>
    public static bool IsCoraPage(Uri? uri, string origin) =>
        OnCora(uri, origin) && !IsTrovePath(uri!.AbsolutePath) && !IsSignInPath(uri.AbsolutePath);

    /// <summary>
    /// CORA's sign-in: /signin, Google's return to /signin-oidc, sign-out and /auth/error. The web view keeps its own
    /// cookie, apart from the computer's browser, so signing in has to happen inside the window.
    /// </summary>
    private static bool IsSignInPath(string path) =>
        path.Equals("/signin", StringComparison.OrdinalIgnoreCase)
        || path.Equals("/signout", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/signin-", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/auth/", StringComparison.OrdinalIgnoreCase);

    private static bool OnCora(Uri? uri, string origin) =>
        uri is { IsAbsoluteUri: true, Scheme: "https" or "http" }
        && uri.GetLeftPart(UriPartial.Authority).Equals(origin, StringComparison.OrdinalIgnoreCase);

    private static bool IsTrovePath(string path) =>
        path.Equals("/trove", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/trove/", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Adds the token once to a user agent the web view reports. With no user agent to add to, there's nothing to set:
    /// a token on its own would hide the engine from every site the window loads.
    /// </summary>
    public static string? WithToken(string? userAgent, string version)
    {
        var baseAgent = userAgent?.Trim() ?? "";
        return baseAgent.Length == 0 ? null
            : baseAgent.Contains("TroveDesktop/", StringComparison.Ordinal) ? baseAgent
            : $"{baseAgent} {UserAgentToken(version)}";
    }
}
