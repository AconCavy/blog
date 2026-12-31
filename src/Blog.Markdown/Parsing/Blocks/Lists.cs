using System.Text.RegularExpressions;

namespace Blog.Markdown.Parsing.Blocks;

internal sealed partial class BlockParser
{
    private readonly record struct ListMarker(
        bool Ordered,
        char Delimiter,
        int Start,
        int Indent,
        int ContentIndent,
        string Content
    );

    [GeneratedRegex(@"^( {0,3})(?:([*+-])|([0-9]{1,9})([.)]))(?=$|[ \t])", RegexOptions.Compiled)]
    private static partial Regex Marker { get; }

    private ListElement ParseList(List<Line> lines, ref int i, ListMarker first)
    {
        var items = new List<MarkdownElement>();
        var loose = false;
        while (i < lines.Count && !IsThematicBreak(lines[i].Text) && TryListMarker(lines[i].Text, out var marker) &&
               SameList(first, marker))
        {
            var inner = new List<Line>
            {
                new(marker.Content, lines[i].HasNewline, SourceStart: lines[i].SourceStart,
                    SourceEnd: lines[i].SourceEnd)
            };
            var allowLazy = MayContinueParagraph(marker.Content);
            var pendingBlank = false;
            i++;
            while (i < lines.Count)
            {
                var line = lines[i];
                if (IsBlank(line.Text))
                {
                    pendingBlank = true;
                    inner.Add(new Line("", line.HasNewline, SourceStart: line.SourceStart, SourceEnd: line.SourceEnd));
                    i++;
                    continue;
                }

                if (IndentWidth(line.Text) < marker.ContentIndent && IsThematicBreak(line.Text)) break;
                if (TryListMarker(line.Text, out var next) && next.Indent < marker.ContentIndent)
                {
                    if (pendingBlank && SameList(first, next)) loose = true;
                    break;
                }

                if (pendingBlank && IsBlank(marker.Content) && inner.All(item => IsBlank(item.Text))) break;
                if (IndentWidth(line.Text) >= marker.ContentIndent)
                {
                    var content = RemoveIndent(line.Text, marker.ContentIndent);
                    inner.Add(new Line(content, line.HasNewline, line.CanSetext, line.SourceStart, line.SourceEnd));
                    allowLazy = MayContinueParagraph(content);
                    pendingBlank = false;
                    i++;
                    continue;
                }

                if (!pendingBlank && allowLazy && !StartsInterruptingBlock(line.Text))
                {
                    inner.Add(line with { CanSetext = false });
                    i++;
                    continue;
                }

                break;
            }

            var siblingFollows = i < lines.Count && !IsThematicBreak(lines[i].Text) &&
                                 TryListMarker(lines[i].Text, out var following) &&
                                 following.Indent < marker.ContentIndent && SameList(first, following);
            while (inner.Count > 1 && IsBlank(inner[^1].Text))
            {
                inner.RemoveAt(inner.Count - 1);
                if (!siblingFollows) i--;
            }

            var children = ParseBlocks(inner, out var separated);
            if (separated) loose = true;
            var isTask = false;
            bool? isChecked = null;
            if (extensions.HasFlag(MarkdownExtensions.TaskList) && children.Count > 0 &&
                children[0] is ParagraphElement paragraph &&
                paragraph.Children.FirstOrDefault() is TextElement { Literal: { } value })
            {
                if (value.Length >= 4 && value[0] == '[' && (value[1] == ' ' || value[1] is 'x' or 'X') &&
                    value[2] == ']' && value[3] is ' ' or '\t')
                {
                    isTask = true;
                    isChecked = value[1] != ' ';
                    children[0] = paragraph with { Children = [new TextElement(value[3..])] };
                }
            }

            items.Add(new ListItemElement(children, isTask, isChecked));
        }

        return new ListElement(items, first.Ordered, first.Start, !loose);
    }

    private static bool TryListMarker(string text, out ListMarker marker)
    {
        marker = default;
        var match = Marker.Match(text);
        if (!match.Success) return false;
        var end = match.Length;
        var column = end;
        while (end < text.Length && text[end] is ' ' or '\t')
        {
            column += text[end] == '\t' ? 4 - column % 4 : 1;
            end++;
        }

        var padding = column - match.Length;
        if (padding == 0) padding = 1;
        if (end == text.Length) padding = 1;
        var content = text[end..];
        if (padding > 4)
        {
            content = RemoveIndent(text[match.Length..], 1, match.Length);
            padding = 1;
        }

        var ordered = match.Groups[3].Success;
        marker = new ListMarker(ordered, ordered ? match.Groups[4].Value[0] : match.Groups[2].Value[0],
            ordered ? int.Parse(match.Groups[3].Value) : 1, match.Groups[1].Length, match.Length + padding,
            content);
        return true;
    }

    private static bool SameList(ListMarker first, ListMarker next) =>
        first.Ordered == next.Ordered && first.Delimiter == next.Delimiter;
}