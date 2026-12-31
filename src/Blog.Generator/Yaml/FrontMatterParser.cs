using System.Globalization;

namespace Blog.Generator.Yaml;

public static class FrontMatterParser
{
    public static FrontMatterDocument Parse(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var normalized = source.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var lines = normalized.Split('\n');
        if (lines.Length == 0 || !string.Equals(lines[0].Trim(), "---", StringComparison.Ordinal))
        {
            return new FrontMatterDocument(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                normalized);
        }

        var closingLine = Array.FindIndex(lines, 1, line => line.Trim() is "---" or "...");
        if (closingLine < 0)
        {
            return new FrontMatterDocument(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                normalized);
        }

        var parsed = SimpleYaml.Parse(string.Join('\n', lines.Skip(1).Take(closingLine - 1)));
        var values = parsed.ToDictionary(item => item.Key, item => item.Value switch
        {
            IReadOnlyList<string> list => string.Join(", ", list),
            _ => Convert.ToString(item.Value, CultureInfo.InvariantCulture) ?? string.Empty
        }, StringComparer.OrdinalIgnoreCase);

        var content = string.Join('\n', lines.Skip(closingLine + 1));
        return new FrontMatterDocument(values, content);
    }

    public static DateTimeOffset? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date)
            ? date
            : null;
    }

    public static IReadOnlyList<string> ParseList(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return Array.Empty<string>();
        value = value.Trim();
        if (value.StartsWith('[') && value.EndsWith(']')) value = value[1..^1];
        return value.Split(',')
            .Select(item => item.Trim().Trim('"', '\''))
            .Where(item => item.Length > 0)
            .ToArray();
    }
}

public sealed record FrontMatterDocument(IReadOnlyDictionary<string, string> Values, string Content);