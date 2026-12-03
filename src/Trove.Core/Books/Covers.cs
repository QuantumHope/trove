namespace Trove.Core.Books;

/// <summary>
/// Cover pictures from Open Library's cover service. Covers load straight from <c>covers.openlibrary.org</c> by cover id,
/// which Open Library doesn't rate-limit; it asks for a link back, which the book's menu and the add panel give.
/// </summary>
public static class Covers
{
    /// <param name="size">S, M or L.</param>
    public static string? Url(long? coverId, char size = 'M') =>
        coverId is > 0 ? $"https://covers.openlibrary.org/b/id/{coverId}-{size}.jpg" : null;
}
