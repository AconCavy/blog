using System.Globalization;

namespace Blog.Markdown.Parsing.Inlines;

internal sealed partial class InternalParser
{
    private void ReadDelimiter(ref int index)
    {
        var start = index;
        var character = _source[index];
        while (index < _source.Length && _source[index] == character) index++;
        var count = index - start;
        if (character == '~' && count > 2)
        {
            AddText(new string(character, count));
            return;
        }

        var before = start == 0 ? '\n' : _source[start - 1];
        var after = index == _source.Length ? '\n' : _source[index];
        var beforeSpace = char.IsWhiteSpace(before);
        var afterSpace = char.IsWhiteSpace(after);
        var beforePunctuation = start > 0 && IsPunctuation(_source, start - 1);
        var afterPunctuation = index < _source.Length && IsPunctuation(_source, index);
        var left = !afterSpace && (!afterPunctuation || beforeSpace || beforePunctuation);
        var right = !beforeSpace && (!beforePunctuation || afterSpace || afterPunctuation);
        var canOpen = character != '_' ? left : left && (!right || beforePunctuation);
        var canClose = character != '_' ? right : right && (!left || afterPunctuation);
        FlushText();
        var node = _nodes.AddLast(Text(new string(character, count)));
        _delimiters.Add(new Delimiter(node, character, count, canOpen, canClose, start));
    }

    private void ProcessDelimiters(int bottom)
    {
        for (var closerIndex = 0; closerIndex < _delimiters.Count; closerIndex++)
        {
            var closer = _delimiters[closerIndex];
            if (closer.Position <= bottom || !closer.CanClose) continue;
            while (closer.Count > 0)
            {
                var openerIndex = closerIndex - 1;
                for (; openerIndex >= 0; openerIndex--)
                {
                    var opener = _delimiters[openerIndex];
                    if (opener.Position <= bottom) break;
                    if (opener.Character != closer.Character || !opener.CanOpen) continue;
                    if (closer.Character == '~' && opener.Count != closer.Count) continue;
                    if (closer.Character != '~' && (opener.CanClose || closer.CanOpen) &&
                        (opener.Count + closer.Count) % 3 == 0 &&
                        (opener.Count % 3 != 0 || closer.Count % 3 != 0)) continue;
                    break;
                }

                if (openerIndex < 0 || _delimiters[openerIndex].Position <= bottom) break;
                var opening = _delimiters[openerIndex];
                var use = closer.Character == '~' ? closer.Count : opening.Count >= 2 && closer.Count >= 2 ? 2 : 1;
                var children = new List<MarkdownElement>();
                var node = opening.Node.Next;
                while (node is not null && node != closer.Node)
                {
                    var next = node.Next;
                    children.Add(node.Value);
                    _nodes.Remove(node);
                    node = next;
                }

                MarkdownElement element = closer.Character == '~'
                    ? new StrikethroughElement(children)
                    : use == 2
                        ? new StrongElement(children)
                        : new EmphasisElement(children);
                _nodes.AddBefore(closer.Node, element);
                opening.Count -= use;
                closer.Count -= use;
                opening.Node.Value = Text(new string(opening.Character, opening.Count));
                closer.Node.Value = Text(new string(closer.Character, closer.Count));
                var remove = closerIndex - openerIndex - 1;
                if (remove > 0)
                {
                    _delimiters.RemoveRange(openerIndex + 1, remove);
                    closerIndex -= remove;
                }

                if (opening.Count == 0)
                {
                    _nodes.Remove(opening.Node);
                    _delimiters.RemoveAt(openerIndex);
                    closerIndex--;
                }

                if (closer.Count == 0)
                {
                    _nodes.Remove(closer.Node);
                    _delimiters.RemoveAt(closerIndex);
                    closerIndex--;
                    break;
                }
            }
        }

        _delimiters.RemoveAll(delimiter => delimiter.Position > bottom);
    }

    private static bool IsPunctuation(string source, int index)
    {
        var c = source[index];
        if (IsAsciiPunctuation(c)) return true;
        if (char.IsLowSurrogate(c) && index > 0 && char.IsHighSurrogate(source[index - 1])) index--;
        return CharUnicodeInfo.GetUnicodeCategory(source, index) is
            UnicodeCategory.ConnectorPunctuation or UnicodeCategory.DashPunctuation or UnicodeCategory.OpenPunctuation
            or
            UnicodeCategory.ClosePunctuation or UnicodeCategory.InitialQuotePunctuation
            or UnicodeCategory.FinalQuotePunctuation or UnicodeCategory.OtherPunctuation or
            UnicodeCategory.MathSymbol or UnicodeCategory.CurrencySymbol or UnicodeCategory.ModifierSymbol
            or UnicodeCategory.OtherSymbol;
    }

    private sealed class Delimiter(
        LinkedListNode<MarkdownElement> node,
        char character,
        int count,
        bool canOpen,
        bool canClose,
        int position)
    {
        public LinkedListNode<MarkdownElement> Node { get; } = node;
        public char Character { get; } = character;
        public int Count { get; set; } = count;
        public bool CanOpen { get; } = canOpen;
        public bool CanClose { get; } = canClose;
        public int Position { get; } = position;
    }
}