using System.Text;
using System.Text.RegularExpressions;

namespace Blog.Markdown.Parsing.Blocks;

internal sealed partial class BlockParser
{
    [GeneratedRegex(
        @"^ {0,3}</?(?:address|article|aside|base|basefont|blockquote|body|caption|center|col|colgroup|dd|details|dialog|dir|div|dl|dt|fieldset|figcaption|figure|footer|form|frame|frameset|h[1-6]|head|header|hr|html|iframe|legend|li|link|main|menu|menuitem|nav|noframes|ol|optgroup|option|p|param|search|section|summary|table|tbody|td|tfoot|th|thead|title|tr|track|ul)(?=[ \t/>]|$)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled, "en-US")]
    private static partial Regex HtmlBlockTag { get; }

    [GeneratedRegex(
        """^ {0,3}(?:<[A-Za-z][A-Za-z0-9-]*(?:[ \t]+[A-Za-z_:][A-Za-z0-9_.:-]*(?:[ \t]*=[ \t]*(?:[^ \t"'=<>`]+|'[^']*'|"[^"]*"))?)*[ \t]*/?>|</[A-Za-z][A-Za-z0-9-]*[ \t]*>)[ \t]*$""",
        RegexOptions.Compiled)]
    private static partial Regex HtmlCompleteTag { get; }

    private static MarkdownElement ParseHtml(List<Line> lines, ref int i, string? end)
    {
        var content = new StringBuilder();
        while (i < lines.Count)
        {
            var line = lines[i];
            if (end is null && IsBlank(line.Text)) break;
            content.Append(line.Text);
            if (line.HasNewline) content.Append('\n');
            i++;
            if (end is not null && line.Text.Contains(end, StringComparison.OrdinalIgnoreCase)) break;
        }

        return new MarkdownElement(MarkdownElementType.HtmlBlock, [], content.ToString());
    }

    private static bool TryHtmlStart(string text, bool interrupting, out string? end)
    {
        end = null;
        var trimmed = text.TrimStart(' ');
        if (text.Length - trimmed.Length > 3) return false;
        var raw = Regex.Match(trimmed, @"^<(script|pre|style|textarea)(?=[ \t>]|$)", RegexOptions.IgnoreCase);
        if (raw.Success)
        {
            end = "</" + raw.Groups[1].Value + ">";
            return true;
        }

        if (trimmed.StartsWith("<!--", StringComparison.Ordinal))
        {
            end = "-->";
            return true;
        }

        if (trimmed.StartsWith("<?", StringComparison.Ordinal))
        {
            end = "?>";
            return true;
        }

        if (trimmed.StartsWith("<![CDATA[", StringComparison.Ordinal))
        {
            end = "]]>";
            return true;
        }

        if (Regex.IsMatch(trimmed, @"^<![A-Z]"))
        {
            end = ">";
            return true;
        }

        return HtmlBlockTag.IsMatch(text) || (!interrupting && HtmlCompleteTag.IsMatch(text));
    }
}