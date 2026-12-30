using Blog.Markdown.Parsing.Inlines;

namespace Blog.Markdown.Parsing.Blocks;

internal sealed partial class BlockParser
{
    private MarkdownElement ResolveInlines(MarkdownElement element)
    {
        if (element.Type is MarkdownElementType.Paragraph
            or MarkdownElementType.Heading
            or MarkdownElementType.TableCell)
        {
            var inlines = legacyCmarkHtmlComments
                ? InlineMarkdownParser.ParseLegacyCmark(element.Text, extensions, _references)
                : InlineMarkdownParser.Parse(element.Text, extensions, _references);
            return element with { Children = inlines, Text = "" };
        }

        var children = element.Children.Select(ResolveInlines).ToArray();
        if (element.Type != MarkdownElementType.ListItem || !element.IsTask || children.Length <= 0 ||
            children[0].Type != MarkdownElementType.Paragraph)
            return element with { Children = children };

        var paragraph = children[0];
        children[0] = paragraph with
        {
            Children =
            [
                new MarkdownElement(MarkdownElementType.TaskMarker, [], IsChecked: element.IsChecked),
                .. paragraph.Children
            ]
        };

        return element with { Children = children };
    }
}