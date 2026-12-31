namespace Blog.Markdown.Parsing.Inlines;

internal sealed partial class InternalParser
{
    private bool TryCloseBracket(ref int index)
    {
        if (_brackets.Count == 0) return false;
        FlushText();
        var bracket = _brackets[^1];
        _brackets.RemoveAt(_brackets.Count - 1);
        if (!bracket.Active) return false;
        var after = index + 1;
        string? url = null;
        string? title = null;
        var end = after;
        if (after < _source.Length && _source[after] == '(' && TryInlineDestination(after, out var destination,
                out var inlineTitle, out var inlineEnd))
        {
            url = destination;
            title = inlineTitle;
            end = inlineEnd;
        }
        else
        {
            var labelStart = bracket.Position + (bracket.Image ? 2 : 1);
            var label = _source[labelStart..index];
            if (after < _source.Length && _source[after] == '[' &&
                TryReferenceLabel(after, out var referenceLabel, out var referenceEnd))
            {
                if (referenceLabel.Length > 0) label = referenceLabel;
                end = referenceEnd;
            }

            if (label.Length is 0 or > 999 ||
                !_references.TryGetValue(NormalizeReference(label), out var reference)) return false;
            url = reference.Url;
            title = reference.Title;
        }

        ProcessDelimiters(bracket.Position);
        var children = new List<MarkdownElement>();
        var node = bracket.Node.Next;
        while (node is not null)
        {
            var next = node.Next;
            children.Add(node.Value);
            _nodes.Remove(node);
            node = next;
        }

        bracket.Node.Value = bracket.Image
            ? new ImageElement(children, url, title)
            : new LinkElement(children, url, title);
        if (!bracket.Image)
        {
            foreach (var previous in _brackets)
            {
                if (!previous.Image)
                    previous.Active = false;
            }
        }

        index = end;
        return true;
    }

    private bool TryReferenceLabel(int start, out string label, out int end)
    {
        for (var i = start + 1; i < _source.Length && i - start <= 1000; i++)
        {
            if (_source[i] == '\\' && i + 1 < _source.Length && IsAsciiPunctuation(_source[i + 1]))
            {
                i++;
                continue;
            }

            if (_source[i] == '[') break;
            if (_source[i] != ']') continue;
            label = _source[(start + 1)..i];
            end = i + 1;
            return true;
        }

        label = string.Empty;
        end = start;
        return false;
    }

    private bool TryInlineDestination(int start, out string destination, out string? title, out int end)
    {
        destination = string.Empty;
        title = null;
        end = start;
        var i = start + 1;
        SkipLinkWhitespace(ref i);
        if (i >= _source.Length) return false;
        var destinationStart = i;
        if (_source[i] == '<')
        {
            destinationStart = ++i;
            while (i < _source.Length && _source[i] != '>')
            {
                if (_source[i] is '<' or '\n' or '\r') return false;
                if (_source[i] == '\\' && i + 1 < _source.Length && IsAsciiPunctuation(_source[i + 1])) i++;
                i++;
            }

            if (i >= _source.Length) return false;
            destination = _source[destinationStart..i++];
        }
        else
        {
            var depth = 0;
            while (i < _source.Length && _source[i] > ' ' && _source[i] != '\x7f')
            {
                if (_source[i] == '\\' && i + 1 < _source.Length && IsAsciiPunctuation(_source[i + 1]))
                {
                    i += 2;
                    continue;
                }

                if (_source[i] == '(')
                {
                    if (++depth > 32) return false;
                }
                else if (_source[i] == ')')
                {
                    if (depth == 0) break;
                    depth--;
                }
                else if (_source[i] == '<') return false;

                i++;
            }

            if (depth != 0) return false;
            destination = _source[destinationStart..i];
        }

        var whitespaceStart = i;
        SkipLinkWhitespace(ref i);
        if (i < _source.Length && _source[i] is '\'' or '"' or '(' && i > whitespaceStart)
        {
            var closer = _source[i] == '(' ? ')' : _source[i];
            var titleStart = ++i;
            while (i < _source.Length && _source[i] != closer)
            {
                if (_source[i] == '(' && closer == ')') return false;
                if (_source[i] == '\\' && i + 1 < _source.Length && IsAsciiPunctuation(_source[i + 1])) i++;
                i++;
            }

            if (i >= _source.Length) return false;
            title = Unescape(_source[titleStart..i++]);
            SkipLinkWhitespace(ref i);
        }

        if (i >= _source.Length || _source[i] != ')') return false;
        destination = Unescape(destination);
        end = i + 1;
        return true;
    }

    private void SkipLinkWhitespace(ref int index)
    {
        while (index < _source.Length && _source[index] is ' ' or '\t' or '\r' or '\n') index++;
    }

    private sealed class Bracket(LinkedListNode<MarkdownElement> node, int position, bool image)
    {
        public LinkedListNode<MarkdownElement> Node { get; } = node;
        public int Position { get; } = position;
        public bool Image { get; } = image;
        public bool Active { get; set; } = true;
    }
}