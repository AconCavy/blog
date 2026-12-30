using System.Text;
using System.Text.RegularExpressions;

namespace Blog.Markdown.Parsing.Blocks;

internal sealed partial class BlockParser
{
    [GeneratedRegex(@"^ {0,3}(`{3,}|~{3,})(.*)$", RegexOptions.Compiled)]
    private static partial Regex Fence { get; }

    private static bool TryFence(string text, out Match fence)
    {
        fence = Fence.Match(text);
        return fence.Success && (fence.Groups[1].Value[0] != '`' || !fence.Groups[2].Value.Contains('`'));
    }

    private MarkdownElement ParseFence(List<Line> lines, ref int i, Match opening)
    {
        var marker = opening.Groups[1].Value;
        var indentation = opening.Groups[1].Index;
        var info = Decode(opening.Groups[2].Value.Trim());
        var content = new StringBuilder();
        i++;
        while (i < lines.Count)
        {
            var line = lines[i];
            var trimmed = line.Text.TrimStart(' ');
            var indent = line.Text.Length - trimmed.Length;
            var count = 0;
            while (count < trimmed.Length && trimmed[count] == marker[0]) count++;
            if (indent <= 3 && count >= marker.Length && IsBlank(trimmed[count..]))
            {
                i++;
                break;
            }

            content.Append(RemoveIndent(line.Text, indentation));
            if (line.HasNewline) content.Append('\n');
            i++;
        }

        return new MarkdownElement(MarkdownElementType.CodeBlock, [], content.ToString(), Title: info);
    }

    private static MarkdownElement ParseIndentedCode(List<Line> lines, ref int i)
    {
        var content = new List<Line>();
        while (i < lines.Count && (IsBlank(lines[i].Text) || IndentWidth(lines[i].Text) >= 4))
        {
            var line = lines[i++];
            content.Add(new Line(RemoveIndent(line.Text, 4), line.HasNewline));
        }

        while (content.Count > 0 && IsBlank(content[^1].Text))
        {
            content.RemoveAt(content.Count - 1);
            i--;
        }

        return new MarkdownElement(MarkdownElementType.CodeBlock, [], JoinLines(content));
    }
}