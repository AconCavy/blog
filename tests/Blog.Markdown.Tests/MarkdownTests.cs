using Blog.Markdown;

namespace Blog.Markdown.Tests;

public sealed class MarkdownTests
{
    [Test]
    public void ParseRendersAtxAndSetextHeadings()
    {
        var html = Markdown.ToHtml("# Title\n\nSubtitle\n---");

        Assert.That(html, Does.Contain("<h1>Title</h1>"));
        Assert.That(html, Does.Contain("<h2>Subtitle</h2>"));
    }

    [Test]
    public void ParseRendersParagraphsEmphasisAndStrongText()
    {
        var html = Markdown.ToHtml("A *small* and **strong** paragraph.");

        Assert.That(html, Does.Contain("<p>A <em>small</em> and <strong>strong</strong> paragraph.</p>"));
    }

    [Test]
    public void ParseEscapesInlineCode()
    {
        var html = Markdown.ToHtml("Use `<tag>` here.");

        Assert.That(html, Does.Contain("<code>&lt;tag&gt;</code>"));
    }

    [Test]
    public void ParseRendersLinksAndImages()
    {
        var html = Markdown.ToHtml("[site](https://example.test \"Example\") and ![alt](image.png)");

        Assert.That(html, Does.Contain("<a href=\"https://example.test\" title=\"Example\">site</a>"));
        Assert.That(html, Does.Contain("<img src=\"image.png\" alt=\"alt\">"));
    }

    [Test]
    public void ParseRendersAutolinks()
    {
        var html = Markdown.ToHtml("<https://example.test>");

        Assert.That(html, Does.Contain("<a href=\"https://example.test\">https://example.test</a>"));
    }

    [Test]
    public void ParseRendersFencedCodeWithLanguageAndEscaping()
    {
        var html = Markdown.ToHtml("```csharp\nif (a < b) {}\n```");

        Assert.That(html, Does.Contain("<code class=\"language-csharp\">"));
        Assert.That(html, Does.Contain("if (a &lt; b) {}"));
    }

    [Test]
    public void ParseRendersNestedAndOrderedLists()
    {
        var html = Markdown.ToHtml("- parent\n  - child\n\n1. first\n2. second");

        Assert.That(html, Does.Contain("<ul>"));
        Assert.That(html, Does.Contain("<ol>"));
        Assert.That(html, Does.Contain("parent"));
        Assert.That(html, Does.Contain("child"));
        Assert.That(html, Does.Contain("second"));
    }

    [Test]
    public void ParseRendersBlockquotes()
    {
        var html = Markdown.ToHtml("> quoted text");

        Assert.That(html, Does.Contain("<blockquote>"));
        Assert.That(html, Does.Contain("<p>quoted text</p>"));
        Assert.That(html, Does.Contain("</blockquote>"));
    }

    [Test]
    public void ParseRendersAlignedTablesWithoutSplittingCodePipes()
    {
        var html = Markdown.ToHtml("Option | Meaning\n:--- | ---:\n`-n|--name` | Name");

        Assert.That(html, Does.Contain("<th style=\"text-align:left\">Option</th>"));
        Assert.That(html, Does.Contain("<th style=\"text-align:right\">Meaning</th>"));
        Assert.That(html, Does.Contain("<code>-n|--name</code>"));
    }

    [Test]
    public void ParseRendersHorizontalRulesAndHardLineBreaks()
    {
        var html = Markdown.ToHtml("first line  \nsecond line\n\n---");

        Assert.That(html, Does.Contain("first line<br>"));
        Assert.That(html, Does.Contain("second line"));
        Assert.That(html, Does.Contain("<hr>"));
    }

    [Test]
    public void ParsePreservesSummaryAsHtmlInsideDetails()
    {
        var html = Markdown.ToHtml("<details>\n\n<summary>More</summary>\n\nBody text\n\n</details>");

        Assert.That(html, Does.Contain("<summary>More</summary>"));
        Assert.That(html, Does.Not.Contain("<p><summary>"));
        Assert.That(html, Does.Contain("<p>Body text</p>"));
    }
}
