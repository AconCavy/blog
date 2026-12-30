using System.Text.RegularExpressions;

namespace Blog.Markdown.Parsing.Blocks;

internal sealed partial class BlockParser
{
    [GeneratedRegex(@"^ {0,3}(=+|-+)[ \t]*$", RegexOptions.Compiled)]
    private static partial Regex SetextHeading { get; }

    private MarkdownElement ParseParagraph(List<Line> lines, ref int i)
    {
        var content = new List<string> { lines[i++].Text.TrimStart(' ', '\t') };
        while (i < lines.Count && !IsBlank(lines[i].Text))
        {
            var text = lines[i].Text;
            var setext = SetextHeading.Match(text);
            if (lines[i].CanSetext && setext.Success)
            {
                i++;
                return new MarkdownElement(MarkdownElementType.Heading, [],
                    string.Join("\n", content).TrimEnd(' ', '\t'), Level: setext.Groups[1].Value[0] == '=' ? 1 : 2);
            }

            if (StartsInterruptingBlock(text)) break;
            content.Add(text.TrimStart(' ', '\t'));
            i++;
        }

        return new MarkdownElement(MarkdownElementType.Paragraph, [],
            string.Join("\n", content).TrimEnd(' ', '\t'));
    }
}