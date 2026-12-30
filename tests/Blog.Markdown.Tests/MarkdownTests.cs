using Blog.Markdown;

namespace Blog.Markdown.Tests;

public sealed class MarkdownTests
{
    [Test]
    public void ParseReturnsHeadingAndParagraphElements()
    {
        var document = MarkdownParser.Parse("# Title\n\nSubtitle\n---");

        Assert.That(document.Blocks.Select(block => block.Type),
            Is.EqualTo(new[] { MarkdownElementType.Heading, MarkdownElementType.Heading }));
        Assert.That(document.Blocks[0].Level, Is.EqualTo(1));
        Assert.That(document.Blocks[1].Level, Is.EqualTo(2));
    }

    [Test]
    public void ParseReturnsNestedEmphasisAndStrongElements()
    {
        var paragraph = MarkdownParser.Parse("A *small* and **strong** paragraph.").Blocks.Single();

        Assert.That(paragraph.Type, Is.EqualTo(MarkdownElementType.Paragraph));
        Assert.That(paragraph.Children.Any(element => element.Type == MarkdownElementType.Emphasis), Is.True);
        Assert.That(paragraph.Children.Any(element => element.Type == MarkdownElementType.Strong), Is.True);
    }

    [Test]
    public void ParseReturnsCodeSpanContentWithoutRenderingHtml()
    {
        var document = MarkdownParser.Parse("Use `<tag>` here.");
        var code = document.Blocks.Single().Children.Single(element => element.Type == MarkdownElementType.CodeSpan);

        Assert.That(code.Text, Is.EqualTo("<tag>"));
        Assert.That(document.Blocks.Single().Type, Is.EqualTo(MarkdownElementType.Paragraph));
    }

    [Test]
    public void ParseReturnsLinkAndImageAttributes()
    {
        var paragraph = MarkdownParser.Parse("[site](https://example.test \"Example\") and ![alt](image.png)").Blocks
            .Single();
        var link = paragraph.Children.Single(element => element.Type == MarkdownElementType.Link);
        var image = paragraph.Children.Single(element => element.Type == MarkdownElementType.Image);

        Assert.That(link.Url, Is.EqualTo("https://example.test"));
        Assert.That(link.Title, Is.EqualTo("Example"));
        Assert.That(link.Children.Single().Text, Is.EqualTo("site"));
        Assert.That(image.Url, Is.EqualTo("image.png"));
        Assert.That(image.Children.Single().Text, Is.EqualTo("alt"));
    }

    [Test]
    public void ParseRecognizesAutolinks()
    {
        var paragraph = MarkdownParser.Parse("<https://example.test>").Blocks.Single();
        var link = paragraph.Children.Single(element => element.Type == MarkdownElementType.Link);

        Assert.That(link.Url, Is.EqualTo("https://example.test"));
    }

    [Test]
    public void ParseReturnsFencedCodeInfoAndContent()
    {
        var code = MarkdownParser.Parse("```csharp\nif (a < b) {}\n```").Blocks.Single();

        Assert.That(code.Type, Is.EqualTo(MarkdownElementType.CodeBlock));
        Assert.That(code.Title, Is.EqualTo("csharp"));
        Assert.That(code.Text, Does.Contain("if (a < b) {}"));
    }

    [Test]
    public void ParseReturnsNestedAndOrderedLists()
    {
        var lists = MarkdownParser.Parse("- parent\n  - child\n\n1. first\n2. second").Blocks;
        var unordered = lists[0];
        var ordered = lists[1];

        Assert.That(unordered.Type, Is.EqualTo(MarkdownElementType.List));
        Assert.That(unordered.IsOrdered, Is.False);
        Assert.That(unordered.Children[0].Children.Any(element => element.Type == MarkdownElementType.List), Is.True);
        Assert.That(ordered.IsOrdered, Is.True);
        Assert.That(ordered.Children, Has.Count.EqualTo(2));
    }

    [Test]
    public void ParseReturnsBlockQuote()
    {
        var quote = MarkdownParser.Parse("> quoted text").Blocks.Single();

        Assert.That(quote.Type, Is.EqualTo(MarkdownElementType.BlockQuote));
        Assert.That(quote.Children.Single().Type, Is.EqualTo(MarkdownElementType.Paragraph));
    }

    [Test]
    public void ParseReturnsTableAlignmentAndDoesNotSplitPipeInCodeSpan()
    {
        var table = MarkdownParser.Parse("Option | Meaning\n:--- | ---:\n`-n|--name` | Name").Blocks.Single();

        Assert.That(table.Type, Is.EqualTo(MarkdownElementType.Table));
        Assert.That(table.Alignments, Is.EqualTo(new[] { MarkdownAlignment.Left, MarkdownAlignment.Right }));
        Assert.That(
            table.Children[1].Children[0].Children.Single(element => element.Type == MarkdownElementType.CodeSpan).Text,
            Is.EqualTo("-n|--name"));
    }

    [Test]
    public void ParseReturnsStrikethroughAndTaskListState()
    {
        var document = MarkdownParser.Parse("- [x] ~~done~~\n- [ ] pending");
        var items = document.Blocks.Single().Children;

        Assert.That(items[0].IsTask, Is.True);
        Assert.That(items[0].IsChecked, Is.True);
        Assert.That(
            items[0].Children.SelectMany(block => block.Children)
                .Any(element => element.Type == MarkdownElementType.Strikethrough), Is.True);
        Assert.That(items[1].IsTask, Is.True);
        Assert.That(items[1].IsChecked, Is.False);
    }

    [Test]
    public void ParseReturnsLineBreakAndThematicBreak()
    {
        var document = MarkdownParser.Parse("first line  \nsecond line\n\n---");

        Assert.That(document.Blocks[0].Children.Any(element => element.Type == MarkdownElementType.HardLineBreak),
            Is.True);
        Assert.That(document.Blocks[1].Type, Is.EqualTo(MarkdownElementType.ThematicBreak));
    }

    [Test]
    public void ParseKeepsRawHtmlAsHtmlBlock()
    {
        var document = MarkdownParser.Parse("<details>\n\n<summary>More</summary>\n\nBody text\n\n</details>");

        Assert.That(document.Blocks.Any(block => block.Type == MarkdownElementType.HtmlBlock), Is.True);
        Assert.That(
            document.Blocks.Any(block =>
                block.Type == MarkdownElementType.Paragraph && block.Children.Any(child => child.Text == "Body text")),
            Is.True);
    }

    [Test]
    public void CommonMarkOptionsDisableGfmExtensions()
    {
        var document = MarkdownParser.Parse("~~deleted~~\n\n| a | b |\n| - | - |",
            new MarkdownParserOptions(MarkdownExtensions.None));

        Assert.That(document.Blocks[0].Children.Any(element => element.Type == MarkdownElementType.Strikethrough),
            Is.False);
        Assert.That(document.Blocks.Any(element => element.Type == MarkdownElementType.Table), Is.False);
    }
}