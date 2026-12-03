namespace Trove.Core.Books;

public static class AuthorLine
{
    /// <summary>"Brandon Sanderson", "A and B", or "A, B and 2 more"; empty when there are none.</summary>
    public static string Of(IReadOnlyList<string> authors) => authors.Count switch
    {
        0 => "",
        1 => authors[0],
        2 => $"{authors[0]} and {authors[1]}",
        3 => $"{authors[0]}, {authors[1]} and {authors[2]}",
        _ => $"{authors[0]}, {authors[1]} and {authors.Count - 2} more",
    };
}
