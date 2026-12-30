using System.Text;
using System.Text.RegularExpressions;

namespace Blog.Markdown;

public static class MarkdownParser
{
    private static readonly Regex HeadingPattern = new(@"^ {0,3}(#{1,6})\s+(.+?)\s*#*\s*$", RegexOptions.Compiled);
    private static readonly Regex ListPattern = new(@"^(?<indent> *)(?<marker>(?:[-+*])|(?:\d+[.)]))\s+(?<text>.*)$", RegexOptions.Compiled);
    private static readonly Regex FencePattern = new(@"^ {0,3}(?<fence>`{3,}|~{3,})(?<info>.*)$", RegexOptions.Compiled);
    private static readonly Regex HtmlBlockPattern = new(@"^\s*</?(?:address|article|aside|blockquote|details|div|dl|fieldset|figure|footer|form|h[1-6]|header|hr|main|nav|ol|p|pre|section|summary|table|ul)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static MarkdownDocument Parse(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var normalized = source.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var lines = normalized.Split('\n');
        return new MarkdownDocument(RenderBlocks(lines, 0, lines.Length));
    }

    private static string RenderBlocks(IReadOnlyList<string> lines, int start, int end)
    {
        var output = new StringBuilder();
        var index = start;
        while (index < end)
        {
            var line = lines[index];
            if (string.IsNullOrWhiteSpace(line))
            {
                index++;
                continue;
            }

            var fence = FencePattern.Match(line);
            if (fence.Success)
            {
                var marker = fence.Groups["fence"].Value;
                var language = fence.Groups["info"].Value.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                var code = new StringBuilder();
                index++;
                while (index < end && !IsClosingFence(lines[index], marker))
                {
                    if (code.Length > 0) code.Append('\n');
                    code.Append(lines[index++]);
                }
                if (index < end) index++;
                var languageClass = string.IsNullOrEmpty(language) ? string.Empty : $" class=\"language-{HtmlRenderer.Encode(language)}\"";
                output.Append("<pre><code").Append(languageClass).Append('>')
                    .Append(HtmlRenderer.Encode(code.ToString())).AppendLine("</code></pre>");
                continue;
            }

            if (TryRenderDetails(lines, ref index, end, output)) continue;

            var heading = HeadingPattern.Match(line);
            if (heading.Success)
            {
                var level = heading.Groups[1].Length;
                output.Append("<h").Append(level).Append('>')
                    .Append(InlineMarkdownParser.Render(heading.Groups[2].Value.Trim()))
                    .Append("</h").Append(level).AppendLine(">");
                index++;
                continue;
            }

            if (index + 1 < end && IsSetextUnderline(lines[index + 1]))
            {
                var level = lines[index + 1].TrimStart()[0] == '=' ? 1 : 2;
                output.Append("<h").Append(level).Append('>')
                    .Append(InlineMarkdownParser.Render(line.Trim()))
                    .Append("</h").Append(level).AppendLine(">");
                index += 2;
                continue;
            }

            if (IsHorizontalRule(line))
            {
                output.AppendLine("<hr>");
                index++;
                continue;
            }

            if (line.TrimStart().StartsWith('>'))
            {
                var quoteLines = new List<string>();
                while (index < end && (lines[index].TrimStart().StartsWith('>') ||
                                       (string.IsNullOrWhiteSpace(lines[index]) && index + 1 < end && lines[index + 1].TrimStart().StartsWith('>'))))
                {
                    var quoteLine = lines[index++];
                    var trimmed = quoteLine.TrimStart();
                    quoteLines.Add(trimmed.StartsWith("> ", StringComparison.Ordinal) ? trimmed[2..] : trimmed[1..]);
                }
                output.AppendLine("<blockquote>");
                output.Append(RenderBlocks(quoteLines, 0, quoteLines.Count));
                output.AppendLine("</blockquote>");
                continue;
            }

            var listMatch = ListPattern.Match(line);
            if (listMatch.Success)
            {
                output.Append(RenderList(lines, ref index, end, listMatch.Groups["indent"].Length));
                continue;
            }

            if (index + 1 < end && IsTableSeparator(lines[index + 1]) && line.Contains('|'))
            {
                output.Append(RenderTable(lines, ref index, end));
                continue;
            }

            if (line.StartsWith("    ", StringComparison.Ordinal) || line.StartsWith('\t'))
            {
                var code = new StringBuilder();
                while (index < end && (lines[index].StartsWith("    ", StringComparison.Ordinal) || lines[index].StartsWith('\t') || string.IsNullOrWhiteSpace(lines[index])))
                {
                    var codeLine = lines[index++];
                    if (string.IsNullOrWhiteSpace(codeLine))
                    {
                        if (index < end && (lines[index].StartsWith("    ", StringComparison.Ordinal) || lines[index].StartsWith('\t'))) code.Append('\n');
                        else break;
                    }
                    else
                    {
                        if (code.Length > 0) code.Append('\n');
                        code.Append(codeLine.StartsWith('\t') ? codeLine[1..] : codeLine[4..]);
                    }
                }
                output.Append("<pre><code>").Append(HtmlRenderer.Encode(code.ToString())).AppendLine("</code></pre>");
                continue;
            }

            if (HtmlBlockPattern.IsMatch(line))
            {
                while (index < end && !string.IsNullOrWhiteSpace(lines[index]))
                    output.AppendLine(lines[index++]);
                continue;
            }

            var paragraph = new List<string>();
            while (index < end && !string.IsNullOrWhiteSpace(lines[index]))
            {
                if (paragraph.Count > 0 && IsBlockStart(lines, index, end)) break;
                paragraph.Add(lines[index++]);
            }
            if (paragraph.Count == 0)
            {
                output.AppendLine(lines[index++]);
                continue;
            }

            output.Append("<p>");
            for (var lineIndex = 0; lineIndex < paragraph.Count; lineIndex++)
            {
                var paragraphLine = paragraph[lineIndex];
                var hardBreak = paragraphLine.EndsWith("  ", StringComparison.Ordinal) || paragraphLine.EndsWith('\\');
                if (paragraphLine.EndsWith('\\')) paragraphLine = paragraphLine[..^1];
                else if (hardBreak) paragraphLine = paragraphLine.TrimEnd();
                output.Append(InlineMarkdownParser.Render(paragraphLine));
                if (lineIndex + 1 < paragraph.Count) output.Append(hardBreak ? "<br>\n" : "\n");
            }
            output.AppendLine("</p>");
        }
        return output.ToString();
    }

    private static string RenderList(IReadOnlyList<string> lines, ref int index, int end, int indentation)
    {
        var firstMatch = ListPattern.Match(lines[index]);
        var ordered = char.IsDigit(firstMatch.Groups["marker"].Value[0]);
        var listTag = ordered ? "ol" : "ul";
        var items = new List<(string Text, List<string> Nested)>();
        while (index < end)
        {
            var match = ListPattern.Match(lines[index]);
            if (!match.Success || match.Groups["indent"].Length != indentation || char.IsDigit(match.Groups["marker"].Value[0]) != ordered) break;
            var text = match.Groups["text"].Value;
            index++;
            var nested = new List<string>();
            while (index < end)
            {
                var next = lines[index];
                var nextMatch = ListPattern.Match(next);
                if (nextMatch.Success && nextMatch.Groups["indent"].Length <= indentation) break;
                if (string.IsNullOrWhiteSpace(next))
                {
                    var lookAhead = index + 1;
                    while (lookAhead < end && string.IsNullOrWhiteSpace(lines[lookAhead])) lookAhead++;
                    if (lookAhead >= end || ListPattern.Match(lines[lookAhead]).Success && ListPattern.Match(lines[lookAhead]).Groups["indent"].Length <= indentation) break;
                    nested.Add(string.Empty);
                    index++;
                    continue;
                }
                var spaces = next.Length - next.TrimStart(' ').Length;
                if (spaces > indentation)
                    nested.Add(next[Math.Min(next.Length, indentation + 2)..]);
                else if (next.StartsWith('\t'))
                    nested.Add(next[1..]);
                else
                    break;
                index++;
            }
            items.Add((text, nested));
        }

        var output = new StringBuilder().Append('<').Append(listTag).AppendLine(">");
        foreach (var item in items)
        {
            output.Append("<li>").Append(InlineMarkdownParser.Render(item.Text));
            if (item.Nested.Count > 0)
            {
                output.AppendLine();
                output.Append(RenderBlocks(item.Nested, 0, item.Nested.Count));
            }
            output.AppendLine("</li>");
        }
        output.Append("</").Append(listTag).AppendLine(">");
        return output.ToString();
    }

    private static string RenderTable(IReadOnlyList<string> lines, ref int index, int end)
    {
        var headers = SplitTableRow(lines[index++]);
        var alignments = SplitTableRow(lines[index++]).Select(GetAlignment).ToArray();
        var output = new StringBuilder("<table>\n<thead>\n<tr>");
        for (var cellIndex = 0; cellIndex < headers.Count; cellIndex++)
            output.Append("<th").Append(AlignmentAttribute(alignments, cellIndex)).Append('>')
                .Append(InlineMarkdownParser.Render(headers[cellIndex].Trim())).AppendLine("</th>");
        output.AppendLine("</tr>\n</thead>\n<tbody>");
        while (index < end && !string.IsNullOrWhiteSpace(lines[index]) && lines[index].Contains('|'))
        {
            var cells = SplitTableRow(lines[index++]);
            output.AppendLine("<tr>");
            for (var cellIndex = 0; cellIndex < headers.Count; cellIndex++)
            {
                var cell = cellIndex < cells.Count ? cells[cellIndex].Trim() : string.Empty;
                output.Append("<td").Append(AlignmentAttribute(alignments, cellIndex)).Append('>')
                    .Append(InlineMarkdownParser.Render(cell)).AppendLine("</td>");
            }
            output.AppendLine("</tr>");
        }
        output.AppendLine("</tbody>\n</table>");
        return output.ToString();
    }

    private static List<string> SplitTableRow(string row)
    {
        var cells = new List<string>();
        var cell = new StringBuilder();
        var codeTicks = 0;
        for (var position = 0; position < row.Length; position++)
        {
            var character = row[position];
            if (character == '`')
            {
                var tickCount = 1;
                while (position + tickCount < row.Length && row[position + tickCount] == '`') tickCount++;
                codeTicks = codeTicks == 0 ? tickCount : codeTicks == tickCount ? 0 : codeTicks;
                cell.Append('`', tickCount);
                position += tickCount - 1;
            }
            else if (character == '|' && codeTicks == 0 && (position == 0 || row[position - 1] != '\\'))
            {
                cells.Add(cell.ToString());
                cell.Clear();
            }
            else
            {
                cell.Append(character);
            }
        }
        cells.Add(cell.ToString());
        if (cells.Count > 0 && string.IsNullOrWhiteSpace(cells[0])) cells.RemoveAt(0);
        if (cells.Count > 0 && string.IsNullOrWhiteSpace(cells[^1])) cells.RemoveAt(cells.Count - 1);
        return cells;
    }

    private static string? GetAlignment(string separator)
    {
        var value = separator.Trim();
        var left = value.StartsWith(':');
        var right = value.EndsWith(':');
        return (left, right) switch
        {
            (true, true) => "center",
            (true, false) => "left",
            (false, true) => "right",
            _ => null
        };
    }

    private static string AlignmentAttribute(IReadOnlyList<string?> alignments, int index) =>
        index < alignments.Count && alignments[index] is { } alignment ? $" style=\"text-align:{alignment}\"" : string.Empty;

    private static bool IsTableSeparator(string line)
    {
        var cells = SplitTableRow(line);
        return cells.Count > 0 && cells.All(cell => Regex.IsMatch(cell.Trim(), @"^:?-{1,}:?$"));
    }

    private static bool TryRenderDetails(IReadOnlyList<string> lines, ref int index, int end, StringBuilder output)
    {
        if (!Regex.IsMatch(lines[index], @"^\s*<details\b", RegexOptions.IgnoreCase)) return false;
        var close = index + 1;
        while (close < end && !Regex.IsMatch(lines[close], @"</details\s*>", RegexOptions.IgnoreCase)) close++;
        if (close == end) return false;
        output.AppendLine(lines[index++]);
        output.Append(RenderBlocks(lines, index, close));
        output.AppendLine(lines[close]);
        index = close + 1;
        return true;
    }

    private static bool IsBlockStart(IReadOnlyList<string> lines, int index, int end)
    {
        var line = lines[index];
        if (HeadingPattern.IsMatch(line) || FencePattern.IsMatch(line) || ListPattern.IsMatch(line) ||
            line.TrimStart().StartsWith('>') || IsHorizontalRule(line) || HtmlBlockPattern.IsMatch(line)) return true;
        return index + 1 < end && line.Contains('|') && IsTableSeparator(lines[index + 1]);
    }

    private static bool IsClosingFence(string line, string marker)
    {
        var trimmed = line.TrimStart();
        return trimmed.StartsWith(new string(marker[0], marker.Length), StringComparison.Ordinal) &&
               trimmed.TakeWhile(character => character == marker[0]).Count() >= marker.Length &&
               trimmed.SkipWhile(character => character == marker[0]).All(char.IsWhiteSpace);
    }

    private static bool IsSetextUnderline(string line) => Regex.IsMatch(line.Trim(), @"^(?:=+|-+)\s*$");

    private static bool IsHorizontalRule(string line) =>
        Regex.IsMatch(line.Trim(), @"^(?:(?:\*\s*){3,}|(?:-\s*){3,}|(?:_\s*){3,})$");
}
