namespace Blog.Markdown.Parsing.Inlines;

internal sealed partial class InternalParser
{
    private static bool IsLineEnding(char c) => c is '\r' or '\n';

    private bool TryLineBreak(ref int index)
    {
        if (_source[index] == '\\' && index + 1 < _source.Length && IsLineEnding(_source[index + 1]))
        {
            Add(new HardLineBreakElement());
            index = SkipLineEnding(index + 1);
            SkipIndent(ref index);
            return true;
        }

        if (!IsLineEnding(_source[index])) return false;
        var spaces = RemoveTrailingSpaces(index);
        Add(spaces >= 2 ? new HardLineBreakElement() : new SoftLineBreakElement());
        index = SkipLineEnding(index);
        SkipIndent(ref index);
        return true;
    }

    private int RemoveTrailingSpaces(int index)
    {
        var start = index;
        while (start > 0 && _source[start - 1] == ' ') start--;
        var count = index - start;
        _text.Length -= count;
        if (_textHasSourceMapping && _textSourceEnd >= 0) _textSourceEnd -= count;
        return count;
    }

    private int SkipLineEnding(int index) =>
        _source[index] == '\r' && index + 1 < _source.Length && _source[index + 1] == '\n' ? index + 2 : index + 1;

    private void SkipIndent(ref int index)
    {
        while (index < _source.Length && _source[index] is ' ' or '\t') index++;
    }
}