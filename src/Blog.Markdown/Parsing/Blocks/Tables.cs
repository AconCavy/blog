using System.Text;

namespace Blog.Markdown.Parsing.Blocks;

internal sealed partial class BlockParser
{
    private MarkdownElement ParseTable(List<Line> lines, ref int i, List<string> headers,
        List<MarkdownAlignment> alignments)
    {
        var rows = new List<MarkdownElement> { TableRow(headers, true) };
        i += 2;
        while (i < lines.Count && !IsBlank(lines[i].Text) && !StartsInterruptingBlock(lines[i].Text))
        {
            var cells = SplitTableRow(lines[i].Text);
            while (cells.Count < headers.Count) cells.Add("");
            if (cells.Count > headers.Count) cells.RemoveRange(headers.Count, cells.Count - headers.Count);
            rows.Add(TableRow(cells, false));
            i++;
        }

        return new MarkdownElement(MarkdownElementType.Table, rows, Alignments: alignments);
    }

    private static MarkdownElement TableRow(List<string> cells, bool header) =>
        new(MarkdownElementType.TableRow,
            cells.Select(cell => new MarkdownElement(MarkdownElementType.TableCell, [],
                    TrimTableWhitespace(cell.AsSpan()).ToString()))
                .ToArray(), IsHeader: header);

    private static bool TryTableHeader(string header, string delimiter, out List<string> cells,
        out List<MarkdownAlignment> alignments)
    {
        cells = SplitTableRow(header);
        var separators = SplitTableRow(delimiter);
        alignments = new List<MarkdownAlignment>();
        if (SetextHeading.IsMatch(delimiter) || cells.Count != separators.Count || cells.Count == 0) return false;
        foreach (var separator in separators)
        {
            if (!TryTableAlignment(TrimTableWhitespace(separator.AsSpan()), out var alignment)) return false;
            alignments.Add(alignment);
        }

        return true;
    }

    private static List<string> SplitTableRow(string text)
    {
        var row = TrimTableWhitespace(text.AsSpan());
        if (row.StartsWith('|')) row = row[1..];
        var cells = new List<string>();
        var cell = new StringBuilder();
        var codeTicks = 0;
        for (var i = 0; i < row.Length; i++)
        {
            if (row[i] == '\\' && i + 1 < row.Length)
            {
                if (row[i + 1] == '|')
                {
                    cell.Append('|');
                    i++;
                    continue;
                }

                cell.Append(row[i]).Append(row[++i]);
                continue;
            }

            if (row[i] == '`')
            {
                var start = i;
                while (i + 1 < row.Length && row[i + 1] == '`') i++;
                var count = i - start + 1;
                if (codeTicks == count) codeTicks = 0;
                else if (codeTicks == 0 && HasClosingTicks(row, i + 1, count)) codeTicks = count;
                cell.Append('`', count);
                continue;
            }

            if (row[i] == '|' && codeTicks == 0)
            {
                cells.Add(cell.ToString());
                cell.Clear();
                if (i == row.Length - 1) return cells;
            }
            else cell.Append(row[i]);
        }

        cells.Add(cell.ToString());
        return cells;
    }

    private static ReadOnlySpan<char> TrimTableWhitespace(ReadOnlySpan<char> value)
    {
        var start = 0;
        while (start < value.Length && value[start] is ' ' or '\t') start++;
        var end = value.Length;
        while (end > start && value[end - 1] is ' ' or '\t') end--;
        return value[start..end];
    }

    private static bool TryTableAlignment(ReadOnlySpan<char> part, out MarkdownAlignment alignment)
    {
        alignment = MarkdownAlignment.None;
        if (part.IsEmpty) return false;

        var hasLeftColon = part[0] == ':';
        var hasRightColon = part[^1] == ':';
        var start = hasLeftColon ? 1 : 0;
        var end = part.Length - (hasRightColon ? 1 : 0);
        if (start >= end) return false;
        for (var i = start; i < end; i++)
            if (part[i] != '-')
                return false;

        alignment = (hasLeftColon, hasRightColon) switch
        {
            (true, true) => MarkdownAlignment.Center,
            (true, false) => MarkdownAlignment.Left,
            (false, true) => MarkdownAlignment.Right,
            _ => MarkdownAlignment.None
        };
        return true;
    }

    private static bool HasClosingTicks(ReadOnlySpan<char> text, int start, int count)
    {
        for (var i = start; i < text.Length; i++)
        {
            if (text[i] != '`') continue;
            var begin = i;
            while (i + 1 < text.Length && text[i + 1] == '`') i++;
            if (i - begin + 1 == count) return true;
        }

        return false;
    }
}