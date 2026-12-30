using System.Text;
using System.Text.RegularExpressions;

namespace Blog.Markdown;

internal static class InlineMarkdownParser
{
    private static readonly Regex BareLinkPattern = new(@"^https?://[^\s<>]+", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex HtmlTagPattern = new(@"^</?[A-Za-z][^>]*>", RegexOptions.Compiled);

    public static string Render(string text)
    {
        var output = new StringBuilder();
        var index = 0;
        while (index < text.Length)
        {
            if (text[index] == '\\' && index + 1 < text.Length && char.IsPunctuation(text[index + 1]))
            {
                output.Append(HtmlRenderer.Encode(text[index + 1].ToString()));
                index += 2;
                continue;
            }

            if (text[index] == '`')
            {
                var tickCount = CountRun(text, index, '`');
                var closing = FindRun(text, index + tickCount, '`', tickCount);
                if (closing >= 0)
                {
                    var code = text.Substring(index + tickCount, closing - index - tickCount).Replace('\n', ' ');
                    if (code.Length > 1 && code[0] == ' ' && code[^1] == ' ' && code.Any(character => character != ' '))
                        code = code[1..^1];
                    output.Append("<code>").Append(HtmlRenderer.Encode(code)).Append("</code>");
                    index = closing + tickCount;
                    continue;
                }
            }

            var image = text[index] == '!' && index + 1 < text.Length && text[index + 1] == '[';
            var bracketStart = image ? index + 1 : index;
            if (text[bracketStart] == '[')
            {
                var bracketEnd = FindClosingBracket(text, bracketStart);
                if (bracketEnd >= 0 && bracketEnd + 1 < text.Length && text[bracketEnd + 1] == '(')
                {
                    var parenEnd = FindClosingParenthesis(text, bracketEnd + 1);
                    if (parenEnd >= 0 && TryParseLinkTarget(text[(bracketEnd + 2)..parenEnd], out var url, out var title))
                    {
                        var label = text[(bracketStart + 1)..bracketEnd];
                        output.Append(image ? "<img src=\"" : "<a href=\"")
                            .Append(HtmlRenderer.Encode(url)).Append('"');
                        if (!string.IsNullOrEmpty(title)) output.Append(" title=\"").Append(HtmlRenderer.Encode(title)).Append('"');
                        if (image)
                            output.Append(" alt=\"").Append(HtmlRenderer.Encode(label)).Append("\">");
                        else
                            output.Append('>').Append(Render(label)).Append("</a>");
                        index = parenEnd + 1;
                        continue;
                    }
                }
            }

            if (text[index] == '<')
            {
                var closing = text.IndexOf('>', index + 1);
                if (closing >= 0)
                {
                    var inner = text[(index + 1)..closing];
                    if (Uri.TryCreate(inner, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeMailto))
                    {
                        var label = HtmlRenderer.Encode(inner);
                        output.Append("<a href=\"").Append(label).Append("\">").Append(label).Append("</a>");
                        index = closing + 1;
                        continue;
                    }
                    var email = inner.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ? inner[7..] : inner;
                    if (email.Contains('@') && !email.Contains(' ') && !email.StartsWith('/') && !email.StartsWith('!'))
                    {
                        var encoded = HtmlRenderer.Encode(email);
                        output.Append("<a href=\"mailto:").Append(encoded).Append("\">").Append(encoded).Append("</a>");
                        index = closing + 1;
                        continue;
                    }
                    var rawTag = text[index..(closing + 1)];
                    if (HtmlTagPattern.IsMatch(rawTag))
                    {
                        output.Append(rawTag);
                        index = closing + 1;
                        continue;
                    }
                }
            }

            var bareLink = BareLinkPattern.Match(text[index..]);
            if (bareLink.Success)
            {
                var link = bareLink.Value.TrimEnd('.', ',', '!', '?', ';', ':', ')', ']');
                if (link.Length > 0)
                {
                    var encoded = HtmlRenderer.Encode(link);
                    output.Append("<a href=\"").Append(encoded).Append("\">").Append(encoded).Append("</a>");
                    index += link.Length;
                    continue;
                }
            }

            if (TryRenderEmphasis(text, index, output, out var consumed))
            {
                index += consumed;
                continue;
            }

            output.Append(HtmlRenderer.Encode(text[index].ToString()));
            index++;
        }
        return output.ToString();
    }

    private static bool TryRenderEmphasis(string text, int index, StringBuilder output, out int consumed)
    {
        consumed = 0;
        string? delimiter = null;
        string? tag = null;
        if (index + 1 < text.Length && (text.AsSpan(index, 2).SequenceEqual("**") || text.AsSpan(index, 2).SequenceEqual("__")))
        {
            delimiter = text.Substring(index, 2);
            tag = "strong";
        }
        else if (text[index] == '*' || text[index] == '_' && (index == 0 || !char.IsWhiteSpace(text[index - 1])))
        {
            delimiter = text[index].ToString();
            tag = "em";
        }
        if (delimiter is null || tag is null) return false;

        var closing = text.IndexOf(delimiter, index + delimiter.Length, StringComparison.Ordinal);
        if (closing <= index + delimiter.Length || char.IsWhiteSpace(text[closing - 1])) return false;
        output.Append('<').Append(tag).Append('>').Append(Render(text[(index + delimiter.Length)..closing]))
            .Append("</").Append(tag).Append('>');
        consumed = closing + delimiter.Length - index;
        return true;
    }

    private static int CountRun(string text, int start, char character)
    {
        var count = 0;
        while (start + count < text.Length && text[start + count] == character) count++;
        return count;
    }

    private static int FindRun(string text, int start, char character, int count)
    {
        for (var index = start; index < text.Length; index++)
        {
            if (text[index] != character) continue;
            var run = CountRun(text, index, character);
            if (run == count) return index;
            index += run - 1;
        }
        return -1;
    }

    private static int FindClosingBracket(string text, int start)
    {
        var depth = 0;
        for (var index = start; index < text.Length; index++)
        {
            if (text[index] == '\\')
            {
                index++;
                continue;
            }
            if (text[index] == '[') depth++;
            else if (text[index] == ']' && --depth == 0) return index;
        }
        return -1;
    }

    private static int FindClosingParenthesis(string text, int start)
    {
        var depth = 0;
        for (var index = start; index < text.Length; index++)
        {
            if (text[index] == '\\')
            {
                index++;
                continue;
            }
            if (text[index] == '(') depth++;
            else if (text[index] == ')' && --depth == 0) return index;
        }
        return -1;
    }

    private static bool TryParseLinkTarget(string target, out string url, out string? title)
    {
        target = target.Trim();
        title = null;
        if (target.StartsWith('<') && target.IndexOf('>') is var closing && closing > 0)
        {
            url = target[1..closing];
            var remaining = target[(closing + 1)..].Trim();
            if (remaining.Length > 1 && (remaining[0] == '"' && remaining[^1] == '"' || remaining[0] == '\'' && remaining[^1] == '\''))
                title = remaining[1..^1];
            return true;
        }

        var quotePosition = target.IndexOfAny(['"', '\'']);
        if (quotePosition >= 0 && target.Length > quotePosition + 1 && target[^1] == target[quotePosition])
        {
            url = target[..quotePosition].Trim();
            title = target[(quotePosition + 1)..^1];
        }
        else
        {
            url = target;
        }
        return url.Length > 0;
    }
}
