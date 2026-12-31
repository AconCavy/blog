using System.Text;
using System.Text.RegularExpressions;
using Blog.Markdown.Parsing.Inlines;

namespace Blog.Markdown.Parsing.Blocks;

internal sealed partial class BlockParser
{
    [GeneratedRegex(
        """^ {0,3}\[((?:\\.|[^\[\]\\]){1,999})\]:[ \t]*(?:\n[ \t]*)?(?:<((?:\\.|[^<>\\\n])*)>|((?:\\.|[^\s\\<>])+))(?:[ \t]+(?:\"((?:\\.|[^\"\\])*)\"|'((?:\\.|[^'\\])*)'|\(((?:\\.|[^()\\])*)\)))?[ \t]*\z""",
        RegexOptions.Compiled)]
    private static partial Regex Reference { get; }

    [GeneratedRegex("""^[ \t]*(?:\"((?:\\.|[^\"\\])*)\"|'((?:\\.|[^'\\])*)'|\(((?:\\.|[^()\\])*)\))[ \t]*$""",
        RegexOptions.Compiled)]
    private static partial Regex ReferenceTitle { get; }

    [GeneratedRegex(
        @"\\([!""#$%&'()*+,\-./:;<=>?@\[\]\\^_`{|}~])|&(?:#[xX][0-9a-fA-F]{1,6}|#[0-9]{1,7}|[a-zA-Z][a-zA-Z0-9]{1,31});",
        RegexOptions.Compiled)]
    private static partial Regex EscapesAndEntities { get; }

    private bool TryReference(List<Line> lines, ref int i)
    {
        if (!Regex.IsMatch(lines[i].Text, @"^ {0,3}\[")) return false;
        var candidate = new StringBuilder();
        Match? match = null;
        var consumed = 0;
        while (i + consumed < lines.Count && consumed < 1000 && candidate.Length <= 4096)
        {
            var line = lines[i + consumed].Text;
            if (IsBlank(line)) break;
            if (consumed > 0) candidate.Append('\n');
            candidate.Append(line);
            consumed++;
            match = Reference.Match(candidate.ToString());
            if (match.Success) break;
            var value = candidate.ToString();
            var close = value.IndexOf("]:", StringComparison.Ordinal);
            if (close >= 0 && !IsBlank(value[(close + 2)..]) &&
                !Regex.IsMatch(value[(close + 2)..], """^[ \t]*(?:\n[ \t]*)?(?:<[^>\n]*>|[^\s]+)[ \t]+["'(]"""))
                return false;
        }

        if (match is null || !match.Success) return false;
        var label = NormalizeLabel(match.Groups[1].Value);
        var url = match.Groups[2].Success ? match.Groups[2].Value : match.Groups[3].Value;
        if (label.Length == 0 || !match.Groups[2].Success && !ValidDestination(url)) return false;
        string? title = null;
        for (var group = 4; group <= 6; group++)
        {
            if (match.Groups[group].Success)
                title = Decode(match.Groups[group].Value);
        }

        if (title is null && i + consumed < lines.Count)
        {
            var titleText = new StringBuilder();
            var titleLines = 0;
            if (Regex.IsMatch(lines[i + consumed].Text, """^[ \t]*["'(]"""))
            {
                while (i + consumed + titleLines < lines.Count && titleLines < 1000 && titleText.Length <= 4096)
                {
                    var line = lines[i + consumed + titleLines].Text;
                    if (IsBlank(line)) break;
                    if (titleLines > 0) titleText.Append('\n');
                    titleText.Append(line);
                    titleLines++;
                    var next = ReferenceTitle.Match(titleText.ToString());
                    if (!next.Success) continue;
                    for (var group = 1; group <= 3; group++)
                    {
                        if (next.Groups[group].Success)
                            title = Decode(next.Groups[group].Value);
                    }

                    consumed += titleLines;
                    break;
                }
            }
        }

        _references.TryAdd(label, (Decode(url), title));
        i += consumed;
        return true;
    }

    private static bool ValidDestination(string destination)
    {
        var depth = 0;
        for (var i = 0; i < destination.Length; i++)
        {
            if (destination[i] == '\\' && i + 1 < destination.Length)
            {
                i++;
                continue;
            }

            if (destination[i] == '(') depth++;
            if (destination[i] == ')' && --depth < 0) return false;
        }

        return depth == 0;
    }

    private static string NormalizeLabel(string label) => InlineMarkdownParser.NormalizeReference(label);

    private static string Decode(string value) => EscapesAndEntities.Replace(value, match =>
    {
        if (match.Groups[1].Success) return match.Groups[1].Value;
        return InlineMarkdownParser.DecodeEntity(match.Value);
    });
}