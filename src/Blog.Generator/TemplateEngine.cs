using System.Collections;
using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace Blog.Generator;

public sealed class TemplateEngine
{
    private readonly string _templateDirectory;
    private readonly ConcurrentDictionary<string, IReadOnlyList<Node>> _templates = new(StringComparer.OrdinalIgnoreCase);

    public TemplateEngine(string templateDirectory)
    {
        _templateDirectory = Path.GetFullPath(templateDirectory);
    }

    public string Render(string templateName, IReadOnlyDictionary<string, object?> model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var output = new StringBuilder();
        RenderNodes(GetTemplate(templateName), new List<object?> { model }, output, 0);
        return output.ToString();
    }

    private IReadOnlyList<Node> GetTemplate(string templateName)
    {
        var fileName = templateName.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ? templateName : templateName + ".html";
        var path = Path.GetFullPath(Path.Combine(_templateDirectory, fileName));
        if (!path.StartsWith(_templateDirectory.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Template path is outside the template directory: {templateName}");
        return _templates.GetOrAdd(path, templatePath =>
        {
            if (!File.Exists(templatePath)) throw new FileNotFoundException($"Template was not found: {templateName}", templatePath);
            return new Parser(File.ReadAllText(templatePath), templateName).Parse();
        });
    }

    private void RenderNodes(IReadOnlyList<Node> nodes, List<object?> contexts, StringBuilder output, int depth)
    {
        if (depth > 64) throw new InvalidOperationException("Template nesting exceeds the maximum depth of 64.");
        foreach (var node in nodes)
        {
            switch (node)
            {
                case TextNode text:
                    output.Append(text.Value);
                    break;
                case VariableNode variable:
                    var value = Lookup(variable.Name, contexts);
                    var textValue = ToText(value);
                    output.Append(variable.Raw ? textValue : WebUtility.HtmlEncode(textValue));
                    break;
                case PartialNode partial:
                    RenderNodes(GetTemplate(partial.Name), contexts, output, depth + 1);
                    break;
                case SectionNode section:
                    RenderSection(section, contexts, output, depth);
                    break;
            }
        }
    }

    private void RenderSection(SectionNode section, List<object?> contexts, StringBuilder output, int depth)
    {
        var value = Lookup(section.Name, contexts);
        if (section.Inverted)
        {
            if (!IsTruthy(value)) RenderNodes(section.Children, contexts, output, depth + 1);
            return;
        }

        if (value is IEnumerable sequence and not string and not IDictionary)
        {
            foreach (var item in sequence)
            {
                contexts.Add(item);
                RenderNodes(section.Children, contexts, output, depth + 1);
                contexts.RemoveAt(contexts.Count - 1);
            }
            return;
        }

        if (IsTruthy(value))
        {
            contexts.Add(value);
            RenderNodes(section.Children, contexts, output, depth + 1);
            contexts.RemoveAt(contexts.Count - 1);
        }
    }

    private static object? Lookup(string name, IReadOnlyList<object?> contexts)
    {
        if (name == ".") return contexts.Count == 0 ? null : contexts[^1];
        var parts = name.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return null;
        for (var contextIndex = contexts.Count - 1; contextIndex >= 0; contextIndex--)
        {
            if (!TryGet(contexts[contextIndex], parts[0], out var value)) continue;
            var found = true;
            for (var partIndex = 1; partIndex < parts.Length; partIndex++)
            {
                if (TryGet(value, parts[partIndex], out var next)) value = next;
                else { found = false; break; }
            }
            if (found) return value;
        }
        return null;
    }

    private static bool TryGet(object? context, string name, out object? value)
    {
        if (context is IReadOnlyDictionary<string, object?> readOnly && readOnly.TryGetValue(name, out value)) return true;
        if (context is IDictionary<string, object?> dictionary && dictionary.TryGetValue(name, out value)) return true;
        if (context is IDictionary untyped)
        {
            foreach (DictionaryEntry entry in untyped)
                if (entry.Key is string key && string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = entry.Value;
                    return true;
                }
        }
        value = null;
        return false;
    }

    private static bool IsTruthy(object? value) => value switch
    {
        null => false,
        bool boolean => boolean,
        string text => text.Length > 0,
        IEnumerable sequence when value is not string => sequence.GetEnumerator().MoveNext(),
        _ => true
    };

    private static string ToText(object? value) => value switch
    {
        null => string.Empty,
        bool boolean => boolean ? "true" : "false",
        IFormattable formattable => formattable.ToString(null, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty,
        _ => value.ToString() ?? string.Empty
    };

    private abstract record Node;
    private sealed record TextNode(string Value) : Node;
    private sealed record VariableNode(string Name, bool Raw) : Node;
    private sealed record PartialNode(string Name) : Node;
    private sealed record SectionNode(string Name, bool Inverted, IReadOnlyList<Node> Children) : Node;

    private sealed class Parser(string source, string templateName)
    {
        private int _index;

        public IReadOnlyList<Node> Parse()
        {
            var nodes = ParseNodes(null, out var closing);
            if (closing is not null) throw new InvalidDataException($"Unexpected closing section '{{{{/{closing}}}}}' in template '{templateName}'.");
            return nodes;
        }

        private IReadOnlyList<Node> ParseNodes(string? expectedClose, out string? closing)
        {
            var nodes = new List<Node>();
            closing = null;
            while (_index < source.Length)
            {
                var open = source.IndexOf("{{", _index, StringComparison.Ordinal);
                if (open < 0)
                {
                    nodes.Add(new TextNode(source[_index..]));
                    _index = source.Length;
                    break;
                }
                if (open > _index) nodes.Add(new TextNode(source[_index..open]));
                _index = open;
                if (source.AsSpan(_index).StartsWith("{{{", StringComparison.Ordinal))
                {
                    var end = source.IndexOf("}}}", _index + 3, StringComparison.Ordinal);
                    if (end < 0) throw new InvalidDataException($"Unclosed raw variable in template '{templateName}'.");
                    nodes.Add(new VariableNode(source[(_index + 3)..end].Trim(), true));
                    _index = end + 3;
                    continue;
                }

                var tokenEnd = source.IndexOf("}}", _index + 2, StringComparison.Ordinal);
                if (tokenEnd < 0) throw new InvalidDataException($"Unclosed template tag in '{templateName}'.");
                var token = source[(_index + 2)..tokenEnd].Trim();
                _index = tokenEnd + 2;
                if (token.Length == 0 || token.StartsWith('!')) continue;
                if (token[0] == '/')
                {
                    closing = token[1..].Trim();
                    if (expectedClose is null || !string.Equals(closing, expectedClose, StringComparison.Ordinal))
                        throw new InvalidDataException($"Unexpected closing section '{{{{/{closing}}}}}' in template '{templateName}'.");
                    return nodes;
                }
                if (token[0] is '#' or '^')
                {
                    var name = token[1..].Trim();
                    if (name.Length == 0) throw new InvalidDataException($"Empty section name in template '{templateName}'.");
                    var children = ParseNodes(name, out var sectionClosing);
                    if (sectionClosing is null) throw new InvalidDataException($"Unclosed section '{{{{{token}}}}}' in template '{templateName}'.");
                    nodes.Add(new SectionNode(name, token[0] == '^', children));
                    continue;
                }
                if (token[0] == '>')
                {
                    var partial = token[1..].Trim();
                    if (partial.Length == 0) throw new InvalidDataException($"Empty partial name in template '{templateName}'.");
                    nodes.Add(new PartialNode(partial));
                    continue;
                }
                var raw = token[0] == '&';
                var variableName = raw ? token[1..].Trim() : token;
                nodes.Add(new VariableNode(variableName, raw));
            }

            if (expectedClose is not null) return nodes;
            return nodes;
        }
    }
}