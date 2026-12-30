using System.Text;

namespace Blog.Markdown.Parsing.Blocks;

internal sealed partial class BlockParser(MarkdownExtensions extensions, bool legacyCmarkHtmlComments)
{
    private readonly record struct Line(string Text, bool HasNewline, bool CanSetext = true);

    private readonly Dictionary<string, (string Url, string? Title)> _references = new(StringComparer.Ordinal);

    public MarkdownDocument Parse(string source)
    {
        source = source.Replace("\r\n", "\n").Replace('\r', '\n').Replace('\0', '\uFFFD');
        var parts = source.Split('\n');
        var lines = new List<Line>(parts.Length);
        for (var i = 0; i < parts.Length; i++)
        {
            if (i == parts.Length - 1 && parts[i].Length == 0) break;
            lines.Add(new Line(parts[i], i < parts.Length - 1));
        }

        var blocks = ParseBlocks(lines);
        return new MarkdownDocument([.. blocks.Select(ResolveInlines)]);
    }

    private List<MarkdownElement> ParseBlocks(List<Line> lines) => ParseBlocks(lines, out _);

    private List<MarkdownElement> ParseBlocks(List<Line> lines, out bool separatedByBlank)
    {
        var blocks = new List<MarkdownElement>();
        separatedByBlank = false;
        var pendingBlank = false;
        var i = 0;
        while (i < lines.Count)
        {
            var text = lines[i].Text;
            if (IsBlank(text))
            {
                pendingBlank = blocks.Count > 0;
                i++;
                continue;
            }

            if (TryReference(lines, ref i))
            {
                if (pendingBlank) separatedByBlank = true;
                continue;
            }

            if (pendingBlank) separatedByBlank = true;
            pendingBlank = false;
            if (TryHeading(text, out var heading))
            {
                blocks.Add(heading);
                i++;
                continue;
            }

            if (IsThematicBreak(text))
            {
                blocks.Add(new MarkdownElement(MarkdownElementType.ThematicBreak, []));
                i++;
                continue;
            }

            if (TryFence(text, out var fence))
            {
                blocks.Add(ParseFence(lines, ref i, fence));
                continue;
            }

            if (IndentWidth(text) >= 4)
            {
                blocks.Add(ParseIndentedCode(lines, ref i));
                continue;
            }

            if (TryHtmlStart(text, false, out var end))
            {
                blocks.Add(ParseHtml(lines, ref i, end));
                continue;
            }

            if (TryQuote(text, out _))
            {
                blocks.Add(ParseQuote(lines, ref i));
                continue;
            }

            if (TryListMarker(text, out var marker))
            {
                blocks.Add(ParseList(lines, ref i, marker));
                continue;
            }

            if (extensions.HasFlag(MarkdownExtensions.Tables) && i + 1 < lines.Count &&
                TryTableHeader(text, lines[i + 1].Text, out var headers, out var alignments))
            {
                blocks.Add(ParseTable(lines, ref i, headers, alignments));
                continue;
            }

            blocks.Add(ParseParagraph(lines, ref i));
        }

        return blocks;
    }

    private static bool StartsInterruptingBlock(string text)
    {
        if (AtxHeading.IsMatch(text) || IsThematicBreak(text) || TryQuote(text, out _) ||
            TryHtmlStart(text, true, out _)) return true;
        if (TryFence(text, out _)) return true;
        return TryListMarker(text, out var marker) && !IsBlank(marker.Content) &&
               (!marker.Ordered || marker.Start == 1);
    }

    private static bool IsThematicBreak(string text)
    {
        var index = 0;
        while (index < text.Length && index < 3 && text[index] == ' ') index++;
        if (index == text.Length || text[index] is not ('*' or '-' or '_')) return false;
        var marker = text[index];
        var count = 0;
        for (; index < text.Length; index++)
        {
            if (text[index] == marker) count++;
            else if (text[index] is not (' ' or '\t')) return false;
        }

        return count >= 3;
    }

    private static bool MayContinueParagraph(string text)
    {
        while (true)
        {
            if (IsThematicBreak(text)) return false;
            if (TryQuote(text, out var content)) text = content;
            else if (TryListMarker(text, out var marker)) text = marker.Content;
            else break;
        }

        return !IsBlank(text) && IndentWidth(text) < 4 && !StartsInterruptingBlock(text);
    }

    private static bool IsBlank(string text) => text.All(ch => ch is ' ' or '\t');

    private static int IndentWidth(string text)
    {
        var column = 0;
        foreach (var ch in text)
        {
            if (ch == ' ') column++;
            else if (ch == '\t') column += 4 - column % 4;
            else break;
        }

        return column;
    }

    private static string RemoveIndent(string text, int columns, int initialColumn = 0)
    {
        var index = 0;
        var column = initialColumn;
        var target = initialColumn + columns;
        while (index < text.Length && column < target && text[index] is ' ' or '\t')
        {
            column += text[index] == '\t' ? 4 - column % 4 : 1;
            index++;
        }

        var remainingColumn = Math.Max(0, column - target);
        var result = new StringBuilder().Append(' ', remainingColumn);
        while (index < text.Length && text[index] is ' ' or '\t')
        {
            var width = text[index] == '\t' ? 4 - column % 4 : 1;
            if (text[index] == '\t' && width == 4 - remainingColumn % 4) result.Append('\t');
            else result.Append(' ', width);
            column += width;
            remainingColumn += width;
            index++;
        }

        return result.Append(text.AsSpan(index)).ToString();
    }

    private static string JoinLines(IEnumerable<Line> lines)
    {
        var result = new StringBuilder();
        foreach (var line in lines)
        {
            result.Append(line.Text);
            if (line.HasNewline) result.Append('\n');
        }

        return result.ToString();
    }
}