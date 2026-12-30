using Blog.Generator;
using Blog.Markdown;

namespace Blog.Generator.Tests;

public sealed class MarkdownHtmlRendererTests
{
    private readonly MarkdownHtmlRenderer _renderer = new();

    [Test]
    public void RenderEscapesTextAndPreservesInlineStructure()
    {
        var html = _renderer.Render(MarkdownParser.Parse("&lt;tag&gt; & **bold**"));

        Assert.That(html, Is.EqualTo("<p>&lt;tag&gt; &amp; <strong>bold</strong></p>\n"));
    }

    [Test]
    public void RenderCanUseLegacyCmarkStrongNesting()
    {
        var options = new MarkdownHtmlRendererOptions(CollapseNestedStrong: true);
        var html = _renderer.Render(MarkdownParser.Parse("****foo****"), options);
        var multiplyNested = _renderer.Render(MarkdownParser.Parse("******foo******"), options);
        var mixedRuns = _renderer.Render(MarkdownParser.Parse("foo******bar*********baz"), options);

        Assert.That(html, Is.EqualTo("<p><strong>foo</strong></p>\n"));
        Assert.That(multiplyNested, Is.EqualTo("<p><strong>foo</strong></p>\n"));
        Assert.That(mixedRuns, Is.EqualTo("<p>foo<strong>bar</strong>***baz</p>\n"));
    }

    [Test]
    public void RenderAppliesTagFilterToRawHtml()
    {
        var html = _renderer.Render(MarkdownParser.Parse("<script>unsafe()</script>"));

        Assert.That(html, Is.EqualTo("&lt;script>unsafe()&lt;/script>"));
    }

    [Test]
    public void RenderCanDisableTagFilter()
    {
        var html = _renderer.Render(MarkdownParser.Parse("<script>unsafe()</script>"),
            new MarkdownHtmlRendererOptions(TagFilter: false));

        Assert.That(html, Does.Contain("<script>unsafe()</script>"));
    }

    [Test]
    public void RenderResolvesRelativeAssetUrls()
    {
        var html = _renderer.Render(MarkdownParser.Parse("[image](./assets/picture.png)"),
            new MarkdownHtmlRendererOptions(UrlResolver: url =>
                url.StartsWith("./assets/", StringComparison.Ordinal) ? "/assets/" + url[9..] : url));

        Assert.That(html, Does.Contain("href=\"/assets/picture.png\""));
    }

    [Test]
    public void RenderProducesGfmTableAndTaskListMarkup()
    {
        var table = _renderer.Render(MarkdownParser.Parse("| a | b |\n| :--- | ---: |\n| x | y |"));
        var tasks = _renderer.Render(MarkdownParser.Parse("- [x] done\n- [ ] pending"));

        Assert.That(table, Does.Contain("<th align=\"left\">a</th>"));
        Assert.That(table, Does.Contain("<td align=\"right\">y</td>"));
        Assert.That(tasks, Does.Contain("<input checked=\"\" disabled=\"\" type=\"checkbox\">"));
        Assert.That(tasks, Does.Contain("<input disabled=\"\" type=\"checkbox\">"));
        Assert.That(tasks, Does.Contain("pending"));
    }

    [Test]
    public void RenderPercentEncodesUnsafeUrlCharacters()
    {
        var link = new MarkdownElement(MarkdownElementType.Link,
            [new MarkdownElement(MarkdownElementType.Text, [], "link")], Url: "/a b/日本");
        var html = _renderer.Render(new MarkdownDocument(
            [new MarkdownElement(MarkdownElementType.Paragraph, [link])]));

        Assert.That(html, Is.EqualTo("<p><a href=\"/a%20b/%E6%97%A5%E6%9C%AC\">link</a></p>\n"));
    }

    [Test]
    public void RenderEmptyCodeBlockDoesNotInsertContent()
    {
        var document = new MarkdownDocument([new MarkdownElement(MarkdownElementType.CodeBlock, [])]);

        Assert.That(_renderer.Render(document), Is.EqualTo("<pre><code></code></pre>\n"));
    }

    [Test]
    public void RenderTableWithoutBodyRowsOmitsTbody()
    {
        var cell = new MarkdownElement(MarkdownElementType.TableCell,
            [new MarkdownElement(MarkdownElementType.Text, [], "header")]);
        var header = new MarkdownElement(MarkdownElementType.TableRow, [cell], IsHeader: true);
        var document = new MarkdownDocument([new MarkdownElement(MarkdownElementType.Table, [header])]);

        Assert.That(_renderer.Render(document),
            Is.EqualTo("<table>\n<thead>\n<tr>\n<th>header</th>\n</tr>\n</thead>\n</table>\n"));
    }

    [Test]
    public void RenderListItemBeginningWithBlockQuoteStartsOnNewLine()
    {
        var paragraph = new MarkdownElement(MarkdownElementType.Paragraph,
            [new MarkdownElement(MarkdownElementType.Text, [], "quote")]);
        var quote = new MarkdownElement(MarkdownElementType.BlockQuote, [paragraph]);
        var item = new MarkdownElement(MarkdownElementType.ListItem, [quote]);
        var document = new MarkdownDocument([new MarkdownElement(MarkdownElementType.List, [item])]);

        Assert.That(_renderer.Render(document),
            Is.EqualTo("<ul>\n<li>\n<blockquote>\n<p>quote</p>\n</blockquote>\n</li>\n</ul>\n"));
    }
}