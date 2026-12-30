using System.Text;

namespace Blog.Markdown.Parsing.Inlines;

internal sealed partial class InternalParser
{
    private bool TryCodeSpan(ref int index)
    {
        var start = index;
        while (index < _source.Length && _source[index] == '`') index++;
        var length = index - start;
        var search = index;
        while (search < _source.Length)
        {
            var next = _source.IndexOf('`', search);
            if (next < 0) break;
            var end = next;
            while (end < _source.Length && _source[end] == '`') end++;
            if (end - next == length)
            {
                var content = _source.AsSpan(index, next - index);
                var normalized = new StringBuilder(content.Length);
                var hasNonSpace = false;
                for (var contentIndex = 0; contentIndex < content.Length; contentIndex++)
                {
                    var character = content[contentIndex];
                    if (character == '\r')
                    {
                        if (contentIndex + 1 < content.Length && content[contentIndex + 1] == '\n') contentIndex++;
                        normalized.Append(' ');
                    }
                    else if (character == '\n') normalized.Append(' ');
                    else
                    {
                        normalized.Append(character);
                        hasNonSpace |= character != ' ';
                    }
                }

                if (normalized.Length >= 2 && normalized[0] == ' ' && normalized[^1] == ' ' && hasNonSpace)
                {
                    normalized.Remove(0, 1);
                    normalized.Length--;
                }

                Add(MarkdownElementType.CodeSpan, normalized.ToString());
                index = end;
                return true;
            }

            search = end;
        }

        AddText(new string('`', length));
        return true;
    }
}