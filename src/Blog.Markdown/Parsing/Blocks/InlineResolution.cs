using Blog.Markdown.Parsing.Inlines;

namespace Blog.Markdown.Parsing.Blocks;

internal sealed partial class BlockParser
{
    private MarkdownElement ResolveInlines(MarkdownElement element)
    {
        if (element is ParagraphElement or HeadingElement or TableCellElement)
        {
            var sourceText = element.Children.FirstOrDefault() is TextElement { Literal: { } literal }
                ? literal
                : null;
            if (sourceText is null && element.SourceRange is { } range)
            {
                var start = range.Start.GetOffset(_source.Length);
                var end = range.End.GetOffset(_source.Length);
                if (start >= 0 && end >= start && end <= _source.Length)
                    sourceText = _source.AsSpan(start, end - start).ToString();
            }

            sourceText ??= string.Empty;
            var sourceOffset = FindInlineSourceOffset(element, sourceText);
            var inlines = legacyCmarkHtmlComments
                ? InlineMarkdownParser.ParseLegacyCmark(sourceText, extensions, _references, sourceOffset)
                : InlineMarkdownParser.Parse(sourceText, extensions, _references, sourceOffset);
            return element switch
            {
                ParagraphElement paragraph => paragraph with { Children = inlines, SourceRange = null },
                HeadingElement heading => heading with { Children = inlines, SourceRange = null },
                TableCellElement cell => cell with { Children = inlines, SourceRange = null },
                _ => throw new InvalidOperationException("Unsupported inline container element.")
            };
        }

        var children = element.Children.Select(ResolveInlines).ToArray();
        if (element is not ListItemElement { IsTask: true, IsChecked: var isChecked } || children.Length <= 0 ||
            children[0] is not ParagraphElement taskParagraph)
            return element with { Children = children };

        children[0] = taskParagraph with
        {
            Children =
            [
                new TaskMarkerElement(isChecked),
                .. taskParagraph.Children
            ]
        };

        return element with { Children = children };
    }

    private int FindInlineSourceOffset(MarkdownElement element, string sourceText)
    {
        if (element.SourceRange is not { } range || sourceText.Length == 0) return -1;
        var sourceStart = range.Start.GetOffset(_source.Length);
        var sourceEnd = range.End.GetOffset(_source.Length);
        if (sourceStart < 0 || sourceEnd < sourceStart || sourceEnd > _source.Length) return -1;
        var relativeOffset = _source.AsSpan(sourceStart, sourceEnd - sourceStart)
            .IndexOf(sourceText.AsSpan(), StringComparison.Ordinal);
        return relativeOffset < 0 ? -1 : sourceStart + relativeOffset;
    }
}