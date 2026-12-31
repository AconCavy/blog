using System.Text;
using System.Text.RegularExpressions;
using Blog.Markdown;

namespace Blog.Generator;

public sealed record MarkdownHtmlRendererOptions(
    bool TagFilter = true,
    Func<string, string>? UrlResolver = null,
    bool CollapseNestedStrong = false);

public sealed class MarkdownHtmlRenderer
{
    private static readonly Regex DisallowedHtmlTag = new(
        @"<(?=/?(?:title|textarea|style|xmp|iframe|noembed|noframes|script|plaintext)(?:\s|>|/))",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public string Render(MarkdownDocument document, MarkdownHtmlRendererOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        options ??= new MarkdownHtmlRendererOptions();
        var output = new StringBuilder();
        foreach (var block in document.Blocks) RenderBlock(output, block, document, options, tightList: false);
        return output.ToString();
    }

    private static void RenderBlock(StringBuilder output, MarkdownElement element, MarkdownDocument document,
        MarkdownHtmlRendererOptions options, bool tightList)
    {
        switch (element.Type)
        {
            case MarkdownElementType.Paragraph:
                if (!tightList) output.Append("<p>");
                RenderInlines(output, element.Children, document, options);
                if (!tightList) output.Append("</p>\n");
                break;
            case MarkdownElementType.Heading:
                output.Append("<h").Append(((HeadingElement)element).Level).Append('>');
                RenderInlines(output, element.Children, document, options);
                output.Append("</h").Append(((HeadingElement)element).Level).Append(">\n");
                break;
            case MarkdownElementType.ThematicBreak:
                output.Append("<hr />\n");
                break;
            case MarkdownElementType.CodeBlock:
                RenderCodeBlock(output, element, document);
                break;
            case MarkdownElementType.HtmlBlock:
                AppendRawHtml(output, document.GetTextSpan(element), options);
                break;
            case MarkdownElementType.BlockQuote:
                output.Append("<blockquote>\n");
                foreach (var child in element.Children) RenderBlock(output, child, document, options, tightList: false);
                output.Append("</blockquote>\n");
                break;
            case MarkdownElementType.List:
                RenderList(output, element, document, options);
                break;
            case MarkdownElementType.ListItem:
                RenderListItem(output, element, document, options, tightList);
                break;
            case MarkdownElementType.Table:
                RenderTable(output, element, document, options);
                break;
            case MarkdownElementType.TableRow:
                foreach (var child in element.Children) RenderBlock(output, child, document, options, tightList: false);
                break;
            case MarkdownElementType.TableCell:
                RenderInlines(output, element.Children, document, options);
                break;
        }
    }

    private static void RenderCodeBlock(StringBuilder output, MarkdownElement element, MarkdownDocument document)
    {
        var codeBlock = (CodeBlockElement)element;
        var language = codeBlock.Info?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        var text = document.GetTextSpan(element);
        output.Append("<pre><code");
        if (!string.IsNullOrEmpty(language))
            output.Append(" class=\"language-").Append(EscapeAttribute(language)).Append('\"');
        output.Append('>');
        EscapeText(output, text);
        if (!text.IsEmpty && text[^1] != '\n') output.Append('\n');
        output.Append("</code></pre>\n");
    }

    private static void RenderList(StringBuilder output, MarkdownElement list, MarkdownDocument document,
        MarkdownHtmlRendererOptions options)
    {
        var listElement = (ListElement)list;
        var tag = listElement.IsOrdered ? "ol" : "ul";
        output.Append('<').Append(tag);
        if (listElement.IsOrdered && listElement.Start != 1)
            output.Append(" start=\"").Append(listElement.Start).Append('\"');
        output.Append(">\n");
        foreach (var item in listElement.Children)
            RenderListItem(output, item, document, options, listElement.IsTight);
        output.Append("</").Append(tag).Append(">\n");
    }

    private static void RenderListItem(StringBuilder output, MarkdownElement item, MarkdownDocument document,
        MarkdownHtmlRendererOptions options, bool tightList)
    {
        var listItem = (ListItemElement)item;
        output.Append("<li>");
        var taskMarkerPending = listItem.IsTask;
        foreach (var child in listItem.Children)
        {
            if (child.Type == MarkdownElementType.Paragraph)
            {
                if (!tightList)
                {
                    if (output[^1] != '\n') output.Append('\n');
                    output.Append("<p>");
                }

                if (taskMarkerPending)
                {
                    output.Append("<input");
                    if (listItem.IsChecked == true) output.Append(" checked=\"\"");
                    output.Append(" disabled=\"\" type=\"checkbox\">");
                    taskMarkerPending = false;
                }

                RenderInlines(output, child.Children, document, options, listItem.IsTask);
                if (!tightList) output.Append("</p>\n");
            }
            else
            {
                if (output[^1] != '\n') output.Append('\n');
                RenderBlock(output, child, document, options, tightList: false);
            }
        }

        output.Append("</li>\n");
    }

    private static void RenderTable(StringBuilder output, MarkdownElement table, MarkdownDocument document,
        MarkdownHtmlRendererOptions options)
    {
        var tableElement = (TableElement)table;
        var rows = tableElement.Children;
        output.Append("<table>\n");
        if (rows.Count > 0)
        {
            output.Append("<thead>\n");
            RenderTableRow(output, rows[0], tableElement.Alignments, document, options, header: true);
            output.Append("</thead>\n");
        }

        if (rows.Count > 1)
        {
            output.Append("<tbody>\n");
            for (var index = 1; index < rows.Count; index++)
                RenderTableRow(output, rows[index], tableElement.Alignments, document, options, header: false);
            output.Append("</tbody>\n");
        }

        output.Append("</table>\n");
    }

    private static void RenderTableRow(StringBuilder output, MarkdownElement row,
        IReadOnlyList<MarkdownAlignment>? alignments, MarkdownDocument document,
        MarkdownHtmlRendererOptions options, bool header)
    {
        output.Append("<tr>\n");
        for (var index = 0; index < row.Children.Count; index++)
        {
            var tag = header ? "th" : "td";
            output.Append('<').Append(tag);
            var alignment = alignments is not null && index < alignments.Count
                ? alignments[index]
                : MarkdownAlignment.None;
            if (alignment != MarkdownAlignment.None)
                output.Append(" align=\"").Append(alignment.ToString().ToLowerInvariant()).Append('\"');
            output.Append('>');
            RenderInlines(output, row.Children[index].Children, document, options);
            output.Append("</").Append(tag).Append(">\n");
        }

        output.Append("</tr>\n");
    }

    private static void RenderInlines(StringBuilder output, IReadOnlyList<MarkdownElement> inlines,
        MarkdownDocument document, MarkdownHtmlRendererOptions options, bool skipTaskMarker = false,
        bool ignoreStrongWrapper = false)
    {
        foreach (var inline in inlines)
        {
            if (skipTaskMarker && inline.Type == MarkdownElementType.TaskMarker) continue;
            switch (inline.Type)
            {
                case MarkdownElementType.Text:
                    EscapeText(output, document.GetTextSpan(inline));
                    break;
                case MarkdownElementType.CodeSpan:
                    output.Append("<code>");
                    EscapeText(output, document.GetTextSpan(inline));
                    output.Append("</code>");
                    break;
                case MarkdownElementType.Emphasis:
                    RenderWrapped(output, "em", inline.Children, document, options);
                    break;
                case MarkdownElementType.Strong:
                    if (ignoreStrongWrapper)
                        RenderInlines(output, inline.Children, document, options, ignoreStrongWrapper: true);
                    else
                        RenderWrapped(output, "strong", inline.Children, document, options,
                            options.CollapseNestedStrong);
                    break;
                case MarkdownElementType.Strikethrough:
                    RenderWrapped(output, "del", inline.Children, document, options);
                    break;
                case MarkdownElementType.Link:
                case MarkdownElementType.Image:
                    RenderLink(output, inline, document, options);
                    break;
                case MarkdownElementType.HtmlInline:
                    AppendRawHtml(output, document.GetTextSpan(inline), options);
                    break;
                case MarkdownElementType.SoftLineBreak:
                    output.Append('\n');
                    break;
                case MarkdownElementType.HardLineBreak:
                    output.Append("<br />\n");
                    break;
                case MarkdownElementType.TaskMarker:
                    break;
            }
        }
    }

    private static void RenderWrapped(StringBuilder output, string tag, IReadOnlyList<MarkdownElement> children,
        MarkdownDocument document, MarkdownHtmlRendererOptions options, bool collapseNestedStrong = false)
    {
        output.Append('<').Append(tag).Append('>');
        RenderInlines(output, children, document, options, ignoreStrongWrapper: collapseNestedStrong);
        output.Append("</").Append(tag).Append('>');
    }

    private static void RenderLink(StringBuilder output, MarkdownElement inline, MarkdownDocument document,
        MarkdownHtmlRendererOptions options)
    {
        var sourceUrl = inline switch
        {
            LinkElement matchedLink => matchedLink.Url,
            ImageElement matchedImage => matchedImage.Url,
            _ => throw new ArgumentException("Element must be a link or image.", nameof(inline))
        };
        var url = options.UrlResolver?.Invoke(sourceUrl) ?? sourceUrl;
        url = EncodeUrl(url);
        if (inline is ImageElement image)
        {
            output.Append("<img src=\"").Append(EscapeAttribute(url)).Append("\" alt=\"")
                .Append(EscapeAttribute(GetPlainText(image.Children, document))).Append('\"');
            if (!string.IsNullOrEmpty(image.Title))
                output.Append(" title=\"").Append(EscapeAttribute(image.Title)).Append('\"');
            output.Append(" />");
            return;
        }

        var linkElement = (LinkElement)inline;
        output.Append("<a href=\"").Append(EscapeAttribute(url)).Append('\"');
        if (!string.IsNullOrEmpty(linkElement.Title))
            output.Append(" title=\"").Append(EscapeAttribute(linkElement.Title)).Append('\"');
        output.Append('>');
        RenderInlines(output, linkElement.Children, document, options);
        output.Append("</a>");
    }

    private static string GetPlainText(IEnumerable<MarkdownElement> elements, MarkdownDocument document)
    {
        var output = new StringBuilder();
        foreach (var element in elements)
        {
            if (element.Type == MarkdownElementType.Text || element.Type == MarkdownElementType.CodeSpan)
                output.Append(document.GetTextSpan(element));
            else output.Append(GetPlainText(element.Children, document));
        }

        return output.ToString();
    }

    private static void AppendRawHtml(StringBuilder output, ReadOnlySpan<char> html,
        MarkdownHtmlRendererOptions options)
    {
        if (options.TagFilter) output.Append(DisallowedHtmlTag.Replace(html.ToString(), "&lt;"));
        else output.Append(html);
    }

    private static string EscapeText(string value)
    {
        var output = new StringBuilder(value.Length);
        EscapeText(output, value.AsSpan());
        return output.ToString();
    }

    private static void EscapeText(StringBuilder output, ReadOnlySpan<char> value)
    {
        foreach (var character in value)
        {
            switch (character)
            {
                case '&': output.Append("&amp;"); break;
                case '<': output.Append("&lt;"); break;
                case '>': output.Append("&gt;"); break;
                case '"': output.Append("&quot;"); break;
                default: output.Append(character); break;
            }
        }
    }

    private static string EscapeAttribute(string value) => EscapeText(value);

    private static string EncodeUrl(string value)
    {
        var output = new StringBuilder(value.Length);
        for (var index = 0; index < value.Length;)
        {
            var rune = Rune.GetRuneAt(value, index);
            if (rune.Value == '%' && index + 2 < value.Length &&
                Uri.IsHexDigit(value[index + 1]) && Uri.IsHexDigit(value[index + 2]))
            {
                output.Append(value, index, 3);
                index += 3;
                continue;
            }

            if (rune.IsAscii && (char.IsAsciiLetterOrDigit((char)rune.Value) ||
                                 "-._~:/?#@!$&'()*+,;=".Contains((char)rune.Value)))
                output.Append((char)rune.Value);
            else
                output.Append(Uri.EscapeDataString(rune.ToString()));
            index += rune.Utf16SequenceLength;
        }

        return output.ToString();
    }
}