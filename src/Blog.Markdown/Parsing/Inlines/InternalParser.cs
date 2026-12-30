using System.Text;

namespace Blog.Markdown.Parsing.Inlines;

internal sealed partial class InternalParser
{
    private readonly string _source;
    private readonly MarkdownExtensions _extensions;
    private readonly bool _allowMalformedHtmlComments;
    private readonly Dictionary<string, (string Url, string? Title)> _references = new(StringComparer.Ordinal);
    private readonly LinkedList<MarkdownElement> _nodes = new();
    private readonly List<Delimiter> _delimiters = [];
    private readonly List<Bracket> _brackets = [];
    private readonly StringBuilder _text = new();

    public InternalParser(string source, MarkdownExtensions extensions,
        IReadOnlyDictionary<string, (string Url, string? Title)>? references,
        bool allowMalformedHtmlComments)
    {
        _source = source;
        _extensions = extensions;
        _allowMalformedHtmlComments = allowMalformedHtmlComments;
        if (references is null) return;
        foreach (var reference in references)
            _references.TryAdd(NormalizeReference(reference.Key), reference.Value);
    }

    public IReadOnlyList<MarkdownElement> Parse()
    {
        for (var i = 0; i < _source.Length;)
        {
            var c = _source[i];
            if (TryLineBreak(ref i)) continue;
            if (c == '\\' && i + 1 < _source.Length)
            {
                if (IsAsciiPunctuation(_source[i + 1]))
                {
                    AddText(_source[i + 1]);
                    i += 2;
                    continue;
                }
            }

            if (c == '`' && TryCodeSpan(ref i)) continue;
            if (c == '&' && TryEntity(ref i)) continue;
            if (c == '<' && TryAngle(ref i)) continue;
            if ((_extensions & MarkdownExtensions.Autolinks) != 0 && TryExtendedAutolink(ref i)) continue;
            if (c is '*' or '_' || c == '~' && (_extensions & MarkdownExtensions.Strikethrough) != 0)
            {
                ReadDelimiter(ref i);
                continue;
            }

            if (c == '[' || c == '!' && i + 1 < _source.Length && _source[i + 1] == '[')
            {
                FlushText();
                var image = c == '!';
                var node = _nodes.AddLast(Text(image ? "![" : "["));
                _brackets.Add(new Bracket(node, i, image));
                i += image ? 2 : 1;
                continue;
            }

            if (c == ']' && TryCloseBracket(ref i)) continue;
            AddText(c);
            i++;
        }

        FlushText();
        ProcessDelimiters(-1);
        return _nodes.ToArray();
    }

    private void AddText(string text) => _text.Append(text);

    private void AddText(char character) => _text.Append(character);

    private void AddText(ReadOnlySpan<char> text) => _text.Append(text);

    private void FlushText()
    {
        if (_text.Length == 0) return;
        _nodes.AddLast(Text(_text.ToString()));
        _text.Clear();
    }

    private void Add(MarkdownElementType type, string text = "")
    {
        FlushText();
        _nodes.AddLast(new MarkdownElement(type, [], text));
    }

    private void AddLink(string label, string url)
    {
        FlushText();
        _nodes.AddLast(new MarkdownElement(MarkdownElementType.Link, [Text(label)], Url: url));
        foreach (var bracket in _brackets)
            if (!bracket.Image)
                bracket.Active = false;
    }

    private static MarkdownElement Text(string text) => new(MarkdownElementType.Text, [], text);

    private static bool IsAsciiPunctuation(char c) =>
        c is >= '!' and <= '/' or >= ':' and <= '@' or >= '[' and <= '`' or >= '{' and <= '~';
}