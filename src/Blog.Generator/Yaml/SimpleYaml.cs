namespace Blog.Generator.Yaml;

public static class SimpleYaml
{
    public static IReadOnlyDictionary<string, object?> Parse(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        List<string>? currentList = null;

        foreach (var originalLine in source.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n')
                     .Split('\n'))
        {
            var line = StripComment(originalLine).TrimEnd();
            if (string.IsNullOrWhiteSpace(line)) continue;

            var trimmed = line.TrimStart();
            if (trimmed.StartsWith("- ", StringComparison.Ordinal) && currentList is not null)
            {
                currentList.Add(ParseScalar(trimmed[2..].Trim()));
                continue;
            }

            var separator = line.IndexOf(':');
            if (separator <= 0) continue;
            var key = line[..separator].Trim();
            if (key.Length == 0) continue;
            var value = line[(separator + 1)..].Trim();
            if (value.Length == 0)
            {
                currentList = new List<string>();
                values[key] = currentList;
            }
            else if (value.StartsWith('[') && value.EndsWith(']'))
            {
                currentList = null;
                values[key] = SplitList(value[1..^1]).Select(ParseScalar).Where(item => item.Length > 0).ToArray();
            }
            else
            {
                currentList = null;
                values[key] = ParseScalar(value);
            }
        }

        return values;
    }

    public static string ParseScalar(string value)
    {
        value = value.Trim();
        if (value.Length >= 2 && value[0] == value[^1] && value[0] is '\'' or '"')
        {
            var quote = value[0];
            value = value[1..^1];
            return quote == '"'
                ? value.Replace("\\\"", "\"", StringComparison.Ordinal).Replace("\\\\", "\\", StringComparison.Ordinal)
                : value.Replace("''", "'", StringComparison.Ordinal);
        }

        return value;
    }

    private static IEnumerable<string> SplitList(string value)
    {
        var start = 0;
        var quote = '\0';
        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];
            if (quote != '\0')
            {
                if (character == quote && (index == 0 || value[index - 1] != '\\')) quote = '\0';
            }
            else if (character is '\'' or '"') quote = character;
            else if (character == ',')
            {
                yield return value[start..index].Trim();
                start = index + 1;
            }
        }

        if (start < value.Length || value.Length > 0) yield return value[start..].Trim();
    }

    private static string StripComment(string line)
    {
        var quote = '\0';
        for (var index = 0; index < line.Length; index++)
        {
            var character = line[index];
            if (quote != '\0')
            {
                if (character == quote && (index == 0 || line[index - 1] != '\\')) quote = '\0';
            }
            else if (character is '\'' or '"') quote = character;
            else if (character == '#' && (index == 0 || char.IsWhiteSpace(line[index - 1]))) return line[..index];
        }

        return line;
    }
}