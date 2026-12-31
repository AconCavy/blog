using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Blog.Markdown.Parsing.Inlines;

internal sealed partial class InternalParser
{
    private static readonly Lazy<Dictionary<string, string>> NamedEntities = new(LoadNamedEntities);

    [GeneratedRegex(@"\G&(?:#[xX][0-9a-fA-F]{1,6}|#[0-9]{1,7}|[a-zA-Z][a-zA-Z0-9]{1,31});", RegexOptions.Compiled)]
    private static partial Regex Entity { get; }

    [GeneratedRegex(@"\G<[a-zA-Z][a-zA-Z0-9.+-]{1,31}:[^<>\x00-\x20]*>", RegexOptions.Compiled)]
    private static partial Regex UriAutolink { get; }

    [GeneratedRegex(
        @"\G<[a-zA-Z0-9.!#$%&'*+/=?^_`{|}~-]+@[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?(?:\.[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?)*>",
        RegexOptions.Compiled)]
    private static partial Regex EmailAutolink { get; }

    [GeneratedRegex(
        @"\G(?:<!--(?:>|->|[\s\S]*?-->)|<\?[\s\S]*?\?>|<![A-Z]+\s+[^>]*>|<!\[CDATA\[[\s\S]*?\]\]>|</[A-Za-z][A-Za-z0-9-]*\s*>|<[A-Za-z][A-Za-z0-9-]*(?:\s+[A-Za-z_:][A-Za-z0-9_.:-]*(?:\s*=\s*(?:[^\s""'=<>`]+|'[^']*'|""[^""]*""))?)*\s*/?>)",
        RegexOptions.Compiled)]
    private static partial Regex Html { get; }

    [GeneratedRegex(@"\G(?:https?://|ftp://|www\.)[^\s<>]+", RegexOptions.IgnoreCase | RegexOptions.Compiled, "en-US")]
    private static partial Regex ExtendedUrl { get; }

    [GeneratedRegex(@"\G[a-zA-Z0-9.+_-]+@[a-zA-Z0-9_-]+(?:\.[a-zA-Z0-9_-]+)+", RegexOptions.Compiled)]
    private static partial Regex ExtendedEmail { get; }

    [GeneratedRegex(@"\G(?:mailto:|xmpp:)[a-zA-Z0-9.+_-]+@[a-zA-Z0-9_-]+(?:\.[a-zA-Z0-9_-]+)+(?:/[a-zA-Z0-9@.]+)?",
        RegexOptions.IgnoreCase | RegexOptions.Compiled, "en-US")]
    private static partial Regex ExtendedProtocol { get; }

    [GeneratedRegex(@"\s+", RegexOptions.Compiled)]
    private static partial Regex Whitespace { get; }

    private bool TryEntity(ref int index)
    {
        var match = Entity.Match(_source, index);
        if (!match.Success) return false;
        var decoded = DecodeEntity(match.Value);
        if (decoded == match.Value) return false;
        AddText(decoded);
        index += match.Length;
        return true;
    }

    private bool TryAngle(ref int index)
    {
        var match = UriAutolink.Match(_source, index);
        var email = false;
        if (!match.Success)
        {
            match = EmailAutolink.Match(_source, index);
            email = match.Success;
        }

        if (match.Success)
        {
            var label = _source.AsSpan(index + 1, match.Length - 2).ToString();
            AddLink(label, email ? "mailto:" + label : label);
            index += match.Length;
            return true;
        }

        match = Html.Match(_source, index);
        if (!match.Success) return false;
        var html = _source.AsSpan(index, match.Length);
        if (!_allowMalformedHtmlComments && html.StartsWith("<!--", StringComparison.Ordinal) &&
            !IsValidHtmlComment(html)) return false;
        var sourceRange = _sourceOffset >= 0
            ? new Range(_sourceOffset + index, _sourceOffset + index + match.Length)
            : (Range?)null;
        Add(new HtmlInlineElement(sourceRange is null ? html.ToString() : null, sourceRange));
        index += match.Length;
        return true;
    }

    private bool TryExtendedAutolink(ref int index)
    {
        var previous = index == 0 ? '\n' : _source[index - 1];
        var match = char.IsWhiteSpace(previous) || previous is '*' or '_' or '~' or '('
            ? ExtendedUrl.Match(_source, index)
            : Match.Empty;
        if (match.Success)
        {
            var value = TrimExtendedUrl(_source.AsSpan(index, match.Length));
            var prefix = value.StartsWith("www.", StringComparison.OrdinalIgnoreCase)
                ? 4
                : value.IndexOf("://".AsSpan()) + 3;
            var host = value[prefix..];
            var hostEnd = host.IndexOfAny(['/', '?', '#', ':']);
            if (hostEnd >= 0) host = host[..hostEnd];
            if (IsValidAutolinkHost(host))
            {
                var link = value.ToString();
                AddLink(link, prefix == 4 ? "http://" + link : link);
                index += value.Length;
                return true;
            }
        }

        if (index > 0 && (char.IsAsciiLetterOrDigit(previous) || previous is '.' or '+' or '-' or '_' or '@'))
            return false;
        match = ExtendedProtocol.Match(_source, index);
        if (match.Success)
        {
            var protocol = _source.AsSpan(index, match.Length);
            var addressEnd = protocol.IndexOf('/');
            var address = addressEnd < 0 ? protocol : protocol[..addressEnd];
            if (!address.EndsWith('-') && !address.EndsWith('_'))
            {
                if (protocol.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) && addressEnd >= 0)
                    protocol = address;
                var link = protocol.ToString();
                AddLink(link, link);
                index += protocol.Length;
                return true;
            }
        }

        match = ExtendedEmail.Match(_source, index);
        if (!match.Success) return false;
        var email = _source.AsSpan(index, match.Length);
        var domain = email[(email.IndexOf('@') + 1)..];
        if (!domain.Contains('.') || !char.IsAsciiLetterOrDigit(domain[^1])) return false;
        var emailAddress = email.ToString();
        AddLink(emailAddress, "mailto:" + emailAddress);
        index += email.Length;
        return true;
    }

    private static ReadOnlySpan<char> TrimExtendedUrl(ReadOnlySpan<char> value)
    {
        var end = value.Length;
        while (end > 0)
        {
            var c = value[end - 1];
            if (c is '?' or '!' or '.' or ',' or ':' or '*' or '_' or '~')
            {
                end--;
                continue;
            }

            if (c == ')' && CountCharacter(value[..end], ')') > CountCharacter(value[..end], '('))
            {
                end--;
                continue;
            }

            if (c == ';')
            {
                var ampersand = value[..end].LastIndexOf('&');
                if (ampersand >= 0 && IsNamedEntityReference(value[ampersand..end]))
                {
                    end = ampersand;
                    continue;
                }
            }

            break;
        }

        return value[..end];
    }

    private static bool IsValidAutolinkHost(ReadOnlySpan<char> host)
    {
        var labels = 0;
        var previousHasUnderscore = false;
        var lastHasUnderscore = false;
        var start = 0;
        while (start <= host.Length)
        {
            var end = host[start..].IndexOf('.');
            if (end < 0) end = host.Length - start;
            var label = host.Slice(start, end);
            if (label.IsEmpty) return false;

            var hasUnderscore = false;
            foreach (var character in label)
            {
                if (char.IsAsciiLetterOrDigit(character) || character == '-') continue;
                if (character != '_') return false;
                hasUnderscore = true;
            }

            if (labels > 0) previousHasUnderscore = lastHasUnderscore;
            lastHasUnderscore = hasUnderscore;
            labels++;
            start += end;
            if (start == host.Length) break;
            start++;
        }

        return labels >= 2 && !lastHasUnderscore && !previousHasUnderscore;
    }

    private static int CountCharacter(ReadOnlySpan<char> value, char character)
    {
        var count = 0;
        foreach (var candidate in value)
        {
            if (candidate == character)
                count++;
        }

        return count;
    }

    private static bool IsNamedEntityReference(ReadOnlySpan<char> value)
    {
        if (value.Length < 3 || value[0] != '&' || value[^1] != ';') return false;
        foreach (var character in value[1..^1])
        {
            if (!char.IsAsciiLetterOrDigit(character))
                return false;
        }

        return true;
    }

    private static bool IsValidHtmlComment(ReadOnlySpan<char> comment)
    {
        if (comment.Length < 7) return false;
        var content = comment[4..^3];
        return content.Length > 0 && content[0] != '>' && content[^1] != '-' &&
               !content.Contains("--", StringComparison.Ordinal);
    }

    internal static string NormalizeReference(string label) => Whitespace.Replace(label.Trim(), " ").ToLowerInvariant()
        .Replace("ß", "ss", StringComparison.Ordinal).Replace("ẞ", "ss", StringComparison.Ordinal);

    private static string Unescape(string value)
    {
        var result = new StringBuilder();
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == '\\' && i + 1 < value.Length && IsAsciiPunctuation(value[i + 1])) result.Append(value[++i]);
            else if (value[i] == '&' && Entity.Match(value, i) is { Success: true } match)
            {
                result.Append(DecodeEntity(match.Value));
                i += match.Length - 1;
            }
            else result.Append(value[i]);
        }

        return result.ToString();
    }

    internal static string DecodeEntity(string entity)
    {
        if (entity.Length > 3 && entity[1] == '#')
        {
            var hex = entity[2] is 'x' or 'X';
            var digits = entity.AsSpan(hex ? 3 : 2, entity.Length - (hex ? 4 : 3));
            if (int.TryParse(digits, hex ? NumberStyles.HexNumber : NumberStyles.None, CultureInfo.InvariantCulture,
                    out var value))
            {
                return value == 0 || value > 0x10ffff || value is >= 0xd800 and <= 0xdfff
                    ? "\ufffd"
                    : char.ConvertFromUtf32(value);
            }
        }

        if (entity[1] != '#' && NamedEntities.Value.TryGetValue(entity, out var decoded))
            return decoded;
        return entity;
    }

    private static Dictionary<string, string> LoadNamedEntities()
    {
        using var stream =
            typeof(InlineMarkdownParser).Assembly.GetManifestResourceStream("Blog.Markdown.entities.json")
            ?? throw new InvalidOperationException("Missing embedded HTML named character references.");
        using var document = JsonDocument.Parse(stream);
        var entities = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in document.RootElement.EnumerateObject())
        {
            if (entry.Name.EndsWith(';'))
                entities.Add(entry.Name, entry.Value.GetProperty("characters").GetString()!);
        }

        return entities;
    }
}