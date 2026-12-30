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
        foreach (var block in document.Blocks) RenderBlock(output, block, options, tightList: false);
        return output.ToString();
    }

    private static void RenderBlock(StringBuilder output, MarkdownElement element, MarkdownHtmlRendererOptions options,
        bool tightList)
    {
        switch (element.Type)
        {
            case MarkdownElementType.Paragraph:
                if (!tightList) output.Append("<p>");
                RenderInlines(output, element.Children, options);
                if (!tightList) output.Append("</p>\n");
                break;
            case MarkdownElementType.Heading:
                output.Append("<h").Append(element.Level).Append('>');
                RenderInlines(output, element.Children, options);
                output.Append("</h").Append(element.Level).Append(">\n");
                break;
            case MarkdownElementType.ThematicBreak:
                output.Append("<hr />\n");
                break;
            case MarkdownElementType.CodeBlock:
                RenderCodeBlock(output, element);
                break;
            case MarkdownElementType.HtmlBlock:
                AppendRawHtml(output, element.Text, options);
                break;
            case MarkdownElementType.BlockQuote:
                output.Append("<blockquote>\n");
                foreach (var child in element.Children) RenderBlock(output, child, options, tightList: false);
                output.Append("</blockquote>\n");
                break;
            case MarkdownElementType.List:
                RenderList(output, element, options);
                break;
            case MarkdownElementType.ListItem:
                RenderListItem(output, element, options, tightList);
                break;
            case MarkdownElementType.Table:
                RenderTable(output, element, options);
                break;
            case MarkdownElementType.TableRow:
                foreach (var child in element.Children) RenderBlock(output, child, options, tightList: false);
                break;
            case MarkdownElementType.TableCell:
                RenderInlines(output, element.Children, options);
                break;
        }
    }

    private static void RenderCodeBlock(StringBuilder output, MarkdownElement element)
    {
        var language = element.Title?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        output.Append("<pre><code");
        if (!string.IsNullOrEmpty(language))
            output.Append(" class=\"language-").Append(EscapeAttribute(language)).Append('\"');
        output.Append('>').Append(EscapeText(element.Text));
        if (element.Text.Length > 0 && !element.Text.EndsWith('\n')) output.Append('\n');
        output.Append("</code></pre>\n");
    }

    private static void RenderList(StringBuilder output, MarkdownElement list, MarkdownHtmlRendererOptions options)
    {
        var tag = list.IsOrdered ? "ol" : "ul";
        output.Append('<').Append(tag);
        if (list.IsOrdered && list.Start != 1) output.Append(" start=\"").Append(list.Start).Append('\"');
        output.Append(">\n");
        foreach (var item in list.Children) RenderListItem(output, item, options, list.IsTight);
        output.Append("</").Append(tag).Append(">\n");
    }

    private static void RenderListItem(StringBuilder output, MarkdownElement item, MarkdownHtmlRendererOptions options,
        bool tightList)
    {
        output.Append("<li>");
        var taskMarkerPending = item.IsTask;
        foreach (var child in item.Children)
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
                    if (item.IsChecked == true) output.Append(" checked=\"\"");
                    output.Append(" disabled=\"\" type=\"checkbox\">");
                    taskMarkerPending = false;
                }

                RenderInlines(output, child.Children, options, item.IsTask);
                if (!tightList) output.Append("</p>\n");
            }
            else
            {
                if (output[^1] != '\n') output.Append('\n');
                RenderBlock(output, child, options, tightList: false);
            }
        }

        output.Append("</li>\n");
    }

    private static void RenderTable(StringBuilder output, MarkdownElement table, MarkdownHtmlRendererOptions options)
    {
        var rows = table.Children;
        output.Append("<table>\n");
        if (rows.Count > 0)
        {
            output.Append("<thead>\n");
            RenderTableRow(output, rows[0], table.Alignments, options, header: true);
            output.Append("</thead>\n");
        }

        if (rows.Count > 1)
        {
            output.Append("<tbody>\n");
            for (var index = 1; index < rows.Count; index++)
                RenderTableRow(output, rows[index], table.Alignments, options, header: false);
            output.Append("</tbody>\n");
        }

        output.Append("</table>\n");
    }

    private static void RenderTableRow(StringBuilder output, MarkdownElement row,
        IReadOnlyList<MarkdownAlignment>? alignments, MarkdownHtmlRendererOptions options, bool header)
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
            RenderInlines(output, row.Children[index].Children, options);
            output.Append("</").Append(tag).Append(">\n");
        }

        output.Append("</tr>\n");
    }

    private static void RenderInlines(StringBuilder output, IReadOnlyList<MarkdownElement> inlines,
        MarkdownHtmlRendererOptions options, bool skipTaskMarker = false, bool ignoreStrongWrapper = false)
    {
        foreach (var inline in inlines)
        {
            if (skipTaskMarker && inline.Type == MarkdownElementType.TaskMarker) continue;
            switch (inline.Type)
            {
                case MarkdownElementType.Text:
                    output.Append(EscapeText(inline.Text));
                    break;
                case MarkdownElementType.CodeSpan:
                    output.Append("<code>").Append(EscapeText(inline.Text)).Append("</code>");
                    break;
                case MarkdownElementType.Emphasis:
                    RenderWrapped(output, "em", inline.Children, options);
                    break;
                case MarkdownElementType.Strong:
                    if (ignoreStrongWrapper) RenderInlines(output, inline.Children, options, ignoreStrongWrapper: true);
                    else RenderWrapped(output, "strong", inline.Children, options, options.CollapseNestedStrong);
                    break;
                case MarkdownElementType.Strikethrough:
                    RenderWrapped(output, "del", inline.Children, options);
                    break;
                case MarkdownElementType.Link:
                case MarkdownElementType.Image:
                    RenderLink(output, inline, options);
                    break;
                case MarkdownElementType.HtmlInline:
                    AppendRawHtml(output, inline.Text, options);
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
        MarkdownHtmlRendererOptions options, bool collapseNestedStrong = false)
    {
        output.Append('<').Append(tag).Append('>');
        RenderInlines(output, children, options, ignoreStrongWrapper: collapseNestedStrong);
        output.Append("</").Append(tag).Append('>');
    }

    private static void RenderLink(StringBuilder output, MarkdownElement inline, MarkdownHtmlRendererOptions options)
    {
        var url = options.UrlResolver?.Invoke(inline.Url ?? string.Empty) ?? inline.Url ?? string.Empty;
        url = EncodeUrl(url);
        if (inline.Type == MarkdownElementType.Image)
        {
            output.Append("<img src=\"").Append(EscapeAttribute(url)).Append("\" alt=\"")
                .Append(EscapeAttribute(GetPlainText(inline.Children))).Append('\"');
            if (!string.IsNullOrEmpty(inline.Title))
                output.Append(" title=\"").Append(EscapeAttribute(inline.Title)).Append('\"');
            output.Append(" />");
            return;
        }

        output.Append("<a href=\"").Append(EscapeAttribute(url)).Append('\"');
        if (!string.IsNullOrEmpty(inline.Title))
            output.Append(" title=\"").Append(EscapeAttribute(inline.Title)).Append('\"');
        output.Append('>');
        RenderInlines(output, inline.Children, options);
        output.Append("</a>");
    }

    private static string GetPlainText(IEnumerable<MarkdownElement> elements)
    {
        var output = new StringBuilder();
        foreach (var element in elements)
        {
            if (element.Type == MarkdownElementType.Text || element.Type == MarkdownElementType.CodeSpan)
                output.Append(element.Text);
            else output.Append(GetPlainText(element.Children));
        }

        return output.ToString();
    }

    private static void AppendRawHtml(StringBuilder output, string html, MarkdownHtmlRendererOptions options)
    {
        output.Append(options.TagFilter ? DisallowedHtmlTag.Replace(html, "&lt;") : html);
    }

    private static string EscapeText(string value) => value.Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal)
        .Replace("\"", "&quot;", StringComparison.Ordinal);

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