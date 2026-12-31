using System.Text;

namespace Blog.Markdown.Parsing.Inlines;

internal sealed partial class InternalParser
{
    private readonly bool _allowMalformedHtmlComments;
    private readonly List<Bracket> _brackets = [];
    private readonly List<Delimiter> _delimiters = [];
    private readonly MarkdownExtensions _extensions;
    private readonly LinkedList<MarkdownElement> _nodes = new();
    private readonly Dictionary<string, (string Url, string? Title)> _references = new(StringComparer.Ordinal);
    private readonly string _source;
    private readonly int _sourceOffset;
    private readonly StringBuilder _text = new();
    private bool _textHasSourceMapping = true;
    private int _textSourceEnd = -1;
    private int _textSourceStart = -1;

    public InternalParser(string source, MarkdownExtensions extensions,
        IReadOnlyDictionary<string, (string Url, string? Title)>? references,
        bool allowMalformedHtmlComments, int sourceOffset = -1)
    {
        _source = source;
        _sourceOffset = sourceOffset;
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
            AddSourceText(c, i);
            i++;
        }

        FlushText();
        ProcessDelimiters(-1);
        return _nodes.ToArray();
    }

    private void AddText(string text)
    {
        if (text.Length > 0) _textHasSourceMapping = false;
        _text.Append(text);
    }

    private void AddText(char character)
    {
        _textHasSourceMapping = false;
        _text.Append(character);
    }

    private void AddText(ReadOnlySpan<char> text)
    {
        if (!text.IsEmpty) _textHasSourceMapping = false;
        _text.Append(text);
    }

    private void AddSourceText(char character, int sourceIndex)
    {
        _text.Append(character);
        if (_sourceOffset < 0 || !_textHasSourceMapping) return;
        if (_textSourceStart < 0)
            _textSourceStart = sourceIndex;
        else if (_textSourceEnd != sourceIndex)
            _textHasSourceMapping = false;
        _textSourceEnd = sourceIndex + 1;
    }

    private void FlushText()
    {
        if (_text.Length == 0) return;
        var sourceRange = _sourceOffset >= 0 && _textHasSourceMapping && _textSourceStart >= 0
            ? new Range(_sourceOffset + _textSourceStart, _sourceOffset + _textSourceEnd)
            : (Range?)null;
        _nodes.AddLast(new TextElement(sourceRange is null ? _text.ToString() : null, sourceRange));
        _text.Clear();
        _textSourceStart = -1;
        _textSourceEnd = -1;
        _textHasSourceMapping = true;
    }

    private void Add(MarkdownElement element)
    {
        FlushText();
        _nodes.AddLast(element);
    }

    private void AddLink(string label, string url)
    {
        FlushText();
        _nodes.AddLast(new LinkElement([Text(label)], url));
        foreach (var bracket in _brackets)
        {
            if (!bracket.Image)
                bracket.Active = false;
        }
    }

    private static TextElement Text(string text) => new(text);

    private static bool IsAsciiPunctuation(char c) =>
        c is >= '!' and <= '/' or >= ':' and <= '@' or >= '[' and <= '`' or >= '{' and <= '~';
}