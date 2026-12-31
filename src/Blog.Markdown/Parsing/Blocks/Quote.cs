namespace Blog.Markdown.Parsing.Blocks;

internal sealed partial class BlockParser
{
    private BlockQuoteElement ParseQuote(List<Line> lines, ref int i)
    {
        var inner = new List<Line>();
        var allowLazy = false;
        while (i < lines.Count)
        {
            var line = lines[i];
            if (TryQuote(line.Text, out var content))
            {
                inner.Add(new Line(content, line.HasNewline, line.CanSetext, line.SourceStart, line.SourceEnd));
                allowLazy = MayContinueParagraph(content);
                i++;
            }
            else if (allowLazy && !IsBlank(line.Text) && !StartsInterruptingBlock(line.Text))
            {
                inner.Add(line with { CanSetext = false });
                i++;
            }
            else break;
        }

        return new BlockQuoteElement(ParseBlocks(inner));
    }

    private static bool TryQuote(string text, out string content)
    {
        var index = 0;
        while (index < text.Length && index < 3 && text[index] == ' ') index++;
        if (index >= text.Length || text[index] != '>')
        {
            content = "";
            return false;
        }

        index++;
        content = index < text.Length && text[index] is ' ' or '\t'
            ? RemoveIndent(text[index..], 1, index)
            : text[index..];
        return true;
    }
}