using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Components;
using Trove.Core.Docs;
using Trove.UI.Docs;
using Trove.UI.Pages;

namespace Trove.Tests;

public sealed partial class GuidePageTests
{
    private static readonly GuidePage[] Pages =
    [
        new("how-trove-works", 1, "01-how-trove-works.md", "How Trove works", "", ""),
        new("saving-and-loading-state", 7, "07-saving-and-loading-state.md", "Saving", "", ""),
    ];

    [Fact]
    public void The_guide_is_built_in_one_tab_per_numbered_page_in_order()
    {
        var slugs = GuidePages.All.Select(p => p.Slug).ToArray();

        Assert.Equal(
        [
            "how-trove-works", "cora-integration", "app-composition", "module-composition",
            "kinds-and-the-board", "sources-and-imports", "saving-and-loading-state", "desktop-window",
        ], slugs);
        Assert.All(GuidePages.All, p =>
        {
            Assert.False(string.IsNullOrWhiteSpace(p.Title));
            Assert.False(string.IsNullOrWhiteSpace(p.Summary));
            Assert.DoesNotContain("summary:", p.Body, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void A_page_reads_its_front_matter_and_the_readme_is_not_a_page()
    {
        var page = GuidePages.Parse("05-kinds.md", "---\r\ntitle: \"Kinds: all of them\"\r\nsummary: The columns.\r\n---\r\n\r\n# Kinds\r\nText");

        Assert.NotNull(page);
        Assert.Equal(("kinds", 5, "Kinds: all of them", "The columns."), (page.Slug, page.Order, page.Title, page.Summary));
        Assert.Equal("# Kinds\nText", page.Body);
        Assert.Null(GuidePages.Parse("README.md", "# Guide"));
        Assert.Null(GuidePages.Parse("notes.md", "# Notes"));
        Assert.Equal("Untitled", GuidePages.Parse("09-x.md", "# Untitled\nBody")!.Title);
        Assert.Equal("---\nIntro\n\n---\nMore", GuidePages.Parse("02-x.md", "---\n---\n---\nIntro\n\n---\nMore")!.Body);
        var dashes = GuidePages.Parse("03-y.md", "---\ntitle: A\nsummary: ---x\n----\n---\nBody")!;
        Assert.Equal(("A", "Body"), (dashes.Title, dashes.Body));
    }

    [Theory]
    [InlineData("01-how-trove-works.md", "page:how-trove-works:")]
    [InlineData("./07-saving-and-loading-state.md#what-the-browser-keeps", "page:saving-and-loading-state:what-the-browser-keeps")]
    [InlineData("#tests", "here:tests")]
    [InlineData("README.md", "repo:docs/guide/README.md")]
    [InlineData("../adr/README.md", "repo:docs/adr/README.md")]
    [InlineData("../../CLAUDE.md#docs", "repo:CLAUDE.md#docs")]
    [InlineData("../../src/Trove.App/", "repo:src/Trove.App/")]
    [InlineData("../../../CORA/README.md", "web:../../../CORA/README.md")]
    [InlineData("https://github.com/QuantumHope/CORA", "web:https://github.com/QuantumHope/CORA")]
    [InlineData("mailto:someone@example.com", "web:mailto:someone@example.com")]
    public void A_link_goes_to_its_tab_its_heading_github_or_the_web(string href, string expected)
    {
        var actual = GuidePages.Resolve(href, Pages) switch
        {
            GuideLink.Page p => $"page:{p.Slug}:{p.Hash}",
            GuideLink.Here h => $"here:{h.Hash}",
            GuideLink.Repo r => $"repo:{r.Path}",
            GuideLink.Web w => $"web:{w.Href}",
            _ => "?",
        };

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Every_link_in_the_guide_lands_somewhere_that_exists()
    {
        var root = RepoRoot();
        var pages = GuidePages.All;
        var ids = pages.ToDictionary(p => p.Slug, p => Ids(GuideMarkdown.ToHtml(p, pages)));
        var problems = new List<string>();

        foreach (var page in pages)
        {
            foreach (Match link in MarkdownLink().Matches(page.Body))
            {
                var href = link.Groups["href"].Value;
                switch (GuidePages.Resolve(href, pages))
                {
                    case GuideLink.Page p when p.Hash.Length > 0 && !ids[p.Slug].Contains(p.Hash):
                        problems.Add($"{page.FileName}: {href} has no heading #{p.Hash}");
                        break;
                    case GuideLink.Here h when !ids[page.Slug].Contains(h.Hash):
                        problems.Add($"{page.FileName}: {href} has no heading here");
                        break;
                    case GuideLink.Web { IsAbsolute: false }:
                        problems.Add($"{page.FileName}: {href} climbs out of the repository, which only works on GitHub");
                        break;
                    case GuideLink.Repo r:
                        var path = Path.Combine(root, r.Path.Split('#')[0].TrimEnd('/'));
                        if (!File.Exists(path) && !Directory.Exists(path))
                        {
                            problems.Add($"{page.FileName}: {href} isn't in the repository");
                        }

                        break;
                }
            }
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void Markdown_shows_raw_html_as_text_and_leaves_diagrams_for_the_script()
    {
        var page = new GuidePage("here", 1, "01-here.md", "Here", "", """
            # What the browser keeps

            <script>alert(1)</script>

            ```mermaid
            flowchart LR
                a["<b>A</b>"] --> b
            ```

            ![Board](../screenshots/home.png)

            [Out](https://example.com) · [Saving](07-saving-and-loading-state.md#tables) · [Up](#what-the-browser-keeps) · [Repo](../../README.md)
            """);

        var html = GuideMarkdown.ToHtml(page, [.. Pages, page]);

        Assert.Contains("<h1 id=\"what-the-browser-keeps\">", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;", html, StringComparison.Ordinal);
        Assert.Contains("<pre class=\"mermaid\">", html, StringComparison.Ordinal);
        Assert.Contains("a[\"&lt;b>A&lt;/b>\"] --> b", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"https://example.com\" target=\"_blank\" rel=\"noopener noreferrer\">Out</a>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"docs/saving-and-loading-state#tables\">Saving</a>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"docs/here#what-the-browser-keeps\" data-hash=\"what-the-browser-keeps\">Up</a>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"https://github.com/QuantumHope/Trove/blob/main/README.md\" target=\"_blank\"", html, StringComparison.Ordinal);
        Assert.Contains("<img src=\"https://raw.githubusercontent.com/QuantumHope/Trove/main/docs/screenshots/home.png\" alt=\"Board\"", html, StringComparison.Ordinal);
    }

    private static HashSet<string> Ids(string html) =>
        [.. IdAttribute().Matches(html).Select(m => m.Groups["id"].Value)];

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Trove.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Couldn't find the repository's root from the test's folder.");
    }

    [GeneratedRegex(@"\[[^\]]*\]\((?<href>[^)\s]+)\)")]
    private static partial Regex MarkdownLink();

    [GeneratedRegex("id=\"(?<id>[^\"]+)\"")]
    private static partial Regex IdAttribute();
}

public sealed class DocsPageTests : BunitContext
{
    public DocsPageTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Fact]
    public void A_page_shows_with_its_tab_marked_and_every_page_as_a_tab()
    {
        var page = Render<Docs>(p => p.Add(d => d.Page, "desktop-window"));

        Assert.Equal(GuidePages.All.Count, page.FindAll(".trove-docs-tab").Count);
        var active = page.Find(".trove-docs-tab[aria-current=page]");
        Assert.Equal("The desktop window", active.TextContent.Trim());
        Assert.Equal("docs/desktop-window", active.GetAttribute("href"));
        Assert.Contains("thin native window", page.Find(".trove-docs-body").TextContent, StringComparison.Ordinal);
        Assert.NotEmpty(page.FindAll(".trove-docs-body pre.mermaid"));
        JSInterop.VerifyInvoke("showPage");
    }

    [Fact]
    public void No_page_or_an_unknown_one_opens_the_first_at_its_own_address()
    {
        var navigation = Services.GetRequiredService<NavigationManager>();

        var page = Render<Docs>(p => p.Add(d => d.Page, "no-such-page"));

        Assert.EndsWith("/docs/how-trove-works", navigation.Uri, StringComparison.Ordinal);
        Assert.Equal("How Trove works", page.Find(".trove-docs-tab[aria-current=page]").TextContent.Trim());
    }
}
