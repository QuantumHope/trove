using Markdig;
using Markdig.Extensions.AutoIdentifiers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Trove.Core.Docs;

namespace Trove.UI.Docs;

/// <summary>
/// Turns a guide page into the HTML the Docs screen shows. Raw HTML in a page is shown as text, never run. Headings get
/// GitHub's ids, so a link to <c>page.md#heading</c> lands in the same place here and on GitHub. Mermaid blocks come
/// out as <c>&lt;pre class="mermaid"&gt;</c> with their text escaped, for docs.js to draw. The front matter is already
/// gone (<see cref="GuidePages.Parse"/>), so a page that opens with a <c>---</c> rule keeps it.
/// </summary>
public static class GuideMarkdown
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .DisableHtml()
        .UseAutoIdentifiers(AutoIdentifierOptions.GitHub)
        .UsePipeTables()
        .UseEmphasisExtras()
        .UseTaskLists()
        .UseAutoLinks()
        .UseDiagrams()
        .Build();

    /// <summary>The page's HTML, with every link pointed where it goes in the app (see <see cref="GuidePages.Resolve"/>).</summary>
    public static string ToHtml(GuidePage page, IReadOnlyList<GuidePage> pages)
    {
        var document = Markdown.Parse(page.Body, Pipeline);
        foreach (var link in document.Descendants<LinkInline>())
        {
            if (link.Url is null)
            {
                continue;
            }

            var target = GuidePages.Resolve(link.Url, pages);
            if (link.IsImage)
            {
                // A picture in the repository is read from GitHub's raw files, since the app doesn't serve docs/.
                if (target is GuideLink.Repo picture)
                {
                    link.Url = picture.RawHref;
                }

                continue;
            }

            Point(link, target, page.Slug);
        }

        foreach (var link in document.Descendants<AutolinkInline>())
        {
            if (!link.IsEmail)
            {
                OpensOutside(link.GetAttributes());
            }
        }

        return document.ToHtml(Pipeline);
    }

    /// <summary>The address of a page's tab, relative to the app's base.</summary>
    public static string PageHref(string slug, string hash = "") => "docs/" + slug + (hash.Length > 0 ? "#" + hash : "");

    private static void Point(LinkInline link, GuideLink target, string currentSlug)
    {
        var attributes = link.GetAttributes();
        switch (target)
        {
            case GuideLink.Page page:
                link.Url = PageHref(page.Slug, page.Hash);
                if (page.Slug == currentSlug && page.Hash.Length > 0)
                {
                    attributes.AddPropertyIfNotExist("data-hash", page.Hash);
                }

                break;
            case GuideLink.Here here:
                // A bare #hash would resolve against <base href="/trove/"> and leave the page; docs.js scrolls instead.
                link.Url = PageHref(currentSlug, here.Hash);
                attributes.AddPropertyIfNotExist("data-hash", here.Hash);
                break;
            case GuideLink.Repo repo:
                link.Url = repo.Href;
                OpensOutside(attributes);
                break;
            case GuideLink.Web web:
                link.Url = web.Href;
                OpensOutside(attributes);
                break;
        }
    }

    private static void OpensOutside(HtmlAttributes attributes)
    {
        attributes.AddPropertyIfNotExist("target", "_blank");
        attributes.AddPropertyIfNotExist("rel", "noopener noreferrer");
    }
}
