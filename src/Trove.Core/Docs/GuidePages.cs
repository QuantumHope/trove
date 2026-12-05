using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace Trove.Core.Docs;

/// <summary>One page of the guide (<c>docs/guide/NN-slug.md</c>).</summary>
/// <param name="Slug">The file name without its number and extension, as the Docs screen's address uses it.</param>
/// <param name="Order">The file name's number, which orders the tabs.</param>
/// <param name="FileName">The file's own name, as other pages link to it.</param>
/// <param name="Title">The tab's name, from the front matter.</param>
/// <param name="Summary">One line on what the page covers, from the front matter.</param>
/// <param name="Body">The Markdown after the front matter.</param>
public sealed record GuidePage(string Slug, int Order, string FileName, string Title, string Summary, string Body);

/// <summary>
/// The guide's pages, built into Trove.Core from <c>docs/guide</c> so the Docs screen, GitHub and HopeLab's Docs tab
/// all read the same files. The README is the folder's index, not a page.
/// </summary>
public static partial class GuidePages
{
    /// <summary>Where a link to another file in the repository opens.</summary>
    public const string RepoBlob = "https://github.com/QuantumHope/Trove/blob/main/";

    /// <summary>Where an image in the repository is read from.</summary>
    public const string RepoRaw = "https://raw.githubusercontent.com/QuantumHope/Trove/main/";

    /// <summary>The guide's folder, from the repository's root.</summary>
    public const string Folder = "docs/guide/";

    private const string ResourcePrefix = "Trove.Guide.";

    private static readonly Lazy<IReadOnlyList<GuidePage>> Embedded = new(() => Load(typeof(GuidePages).Assembly));

    /// <summary>Every page, in order.</summary>
    public static IReadOnlyList<GuidePage> All => Embedded.Value;

    /// <summary>The page with this slug, or null.</summary>
    public static GuidePage? Find(IReadOnlyList<GuidePage> pages, string? slug) =>
        slug is null ? null : pages.FirstOrDefault(p => string.Equals(p.Slug, slug, StringComparison.OrdinalIgnoreCase));

    internal static IReadOnlyList<GuidePage> Load(Assembly assembly)
    {
        var pages = new List<GuidePage>();
        foreach (var name in assembly.GetManifestResourceNames())
        {
            if (!name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            {
                continue;
            }

            using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream, Encoding.UTF8);
            if (Parse(name[ResourcePrefix.Length..], reader.ReadToEnd()) is { } page)
            {
                pages.Add(page);
            }
        }

        return [.. pages.OrderBy(p => p.Order).ThenBy(p => p.Slug, StringComparer.Ordinal)];
    }

    /// <summary>
    /// A page from its file name and text, or null for a file that isn't one (the README, or a name without a
    /// number). The title falls back to the first heading, then the slug.
    /// </summary>
    public static GuidePage? Parse(string fileName, string text)
    {
        var match = FileNamePattern().Match(fileName);
        if (!match.Success)
        {
            return null;
        }

        var order = int.Parse(match.Groups["order"].Value, System.Globalization.CultureInfo.InvariantCulture);
        var slug = match.Groups["slug"].Value;
        var (front, body) = SplitFrontMatter(text.Replace("\r\n", "\n", StringComparison.Ordinal));
        var title = front.GetValueOrDefault("title");
        if (string.IsNullOrWhiteSpace(title))
        {
            title = FirstHeading().Match(body) is { Success: true } heading ? heading.Groups["text"].Value.Trim() : slug;
        }

        return new GuidePage(slug, order, fileName, title, front.GetValueOrDefault("summary") ?? "", body);
    }

    private static (Dictionary<string, string> Front, string Body) SplitFrontMatter(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!text.StartsWith("---\n", StringComparison.Ordinal))
        {
            return (values, text);
        }

        // The closing line is exactly "---", so a "----" rule or "---x" inside a value doesn't end it.
        var close = ClosingLine().Match(text, 3);
        if (!close.Success)
        {
            return (values, text);
        }

        var end = close.Index;

        foreach (var line in (end > 4 ? text[4..end] : "").Split('\n'))
        {
            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0 || char.IsWhiteSpace(line[0]))
            {
                continue;
            }

            var value = line[(colon + 1)..].Trim();
            if (value.Length >= 2 && (value[0] == '"' || value[0] == '\'') && value[^1] == value[0])
            {
                value = value[1..^1];
            }

            values[line[..colon].Trim()] = value;
        }

        var after = end + close.Length;
        return (values, after >= text.Length ? "" : text[after..].TrimStart('\n'));
    }

    /// <summary>
    /// Where a link written in a guide page goes. Links are written for GitHub, relative to <c>docs/guide/</c>, so a
    /// link to another page opens its tab here, <c>#heading</c> stays on the page, another file in the repository
    /// opens on GitHub, and anything with a scheme is left alone.
    /// </summary>
    public static GuideLink Resolve(string href, IReadOnlyList<GuidePage> pages)
    {
        href = href.Trim();
        if (href.StartsWith('#'))
        {
            return new GuideLink.Here(href[1..]);
        }

        if (href.StartsWith("//", StringComparison.Ordinal) || SchemePattern().IsMatch(href))
        {
            return new GuideLink.Web(href);
        }

        var hashAt = href.IndexOf('#', StringComparison.Ordinal);
        var path = hashAt < 0 ? href : href[..hashAt];
        var hash = hashAt < 0 ? "" : href[(hashAt + 1)..];
        var queryAt = path.IndexOf('?', StringComparison.Ordinal);
        if (queryAt >= 0)
        {
            path = path[..queryAt];
        }

        if (RepoPath(path) is not { } repoPath)
        {
            return new GuideLink.Web(href);
        }

        if (repoPath.StartsWith(Folder, StringComparison.Ordinal)
            && pages.FirstOrDefault(p => p.FileName == repoPath[Folder.Length..]) is { } page)
        {
            return new GuideLink.Page(page.Slug, hash);
        }

        return new GuideLink.Repo(repoPath + (hash.Length > 0 ? "#" + hash : ""));
    }

    /// <summary>A path relative to the guide's folder, as a path from the repository's root; null if it leaves the repo.</summary>
    internal static string? RepoPath(string relative)
    {
        var parts = new List<string>(Folder.TrimEnd('/').Split('/'));
        if (relative.StartsWith('/'))
        {
            parts.Clear();
        }

        foreach (var part in relative.Split('/'))
        {
            if (part is "" or ".")
            {
                continue;
            }

            if (part == "..")
            {
                if (parts.Count == 0)
                {
                    return null;
                }

                parts.RemoveAt(parts.Count - 1);
                continue;
            }

            parts.Add(Uri.UnescapeDataString(part));
        }

        var joined = string.Join('/', parts);
        return relative.EndsWith('/') && joined.Length > 0 ? joined + "/" : joined;
    }

    [GeneratedRegex(@"^(?<order>\d+)-(?<slug>[a-z0-9-]+)\.md$")]
    private static partial Regex FileNamePattern();

    [GeneratedRegex(@"\n?^---[ \t]*(\n|$)", RegexOptions.Multiline)]
    private static partial Regex ClosingLine();

    [GeneratedRegex(@"^#\s+(?<text>.+)$", RegexOptions.Multiline)]
    private static partial Regex FirstHeading();

    [GeneratedRegex(@"^[a-zA-Z][a-zA-Z0-9+.-]*:")]
    private static partial Regex SchemePattern();
}

/// <summary>Where a link in a guide page goes: see <see cref="GuidePages.Resolve"/>.</summary>
public abstract record GuideLink
{
    private GuideLink()
    {
    }

    /// <summary>Another page of the guide, and a heading on it if the link names one.</summary>
    public sealed record Page(string Slug, string Hash) : GuideLink;

    /// <summary>A heading on the page the link is on.</summary>
    public sealed record Here(string Hash) : GuideLink;

    /// <summary>Another file in the repository, from its root; it opens on GitHub.</summary>
    public sealed record Repo(string Path) : GuideLink
    {
        public string Href => GuidePages.RepoBlob + Path;

        /// <summary>The file itself, for an image: GitHub's blob page is a page, not the picture.</summary>
        public string RawHref => GuidePages.RepoRaw + Path;
    }

    /// <summary>
    /// Anywhere else, left as written: an address with a scheme, or a relative path that climbs out of the repository.
    /// The second works on GitHub but not in the app, so the guide's link test refuses it (<see cref="IsAbsolute"/>).
    /// </summary>
    public sealed record Web(string Href) : GuideLink
    {
        /// <summary>True for an address with a scheme, which opens the same anywhere.</summary>
        public bool IsAbsolute => Href.StartsWith("//", StringComparison.Ordinal) || Href.Contains(':', StringComparison.Ordinal);
    }
}
