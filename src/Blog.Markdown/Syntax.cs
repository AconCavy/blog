namespace Blog.Markdown;

[Flags]
public enum MarkdownExtensions
{
    None = 0,
    Tables = 1,
    Strikethrough = 2,
    Autolinks = 4,
    TaskList = 8,
    Gfm = Tables | Strikethrough | Autolinks | TaskList
}

public sealed record MarkdownParserOptions(
    MarkdownExtensions Extensions = MarkdownExtensions.Gfm,
    bool LegacyCmarkHtmlComments = false);

public sealed record MarkdownDocument(string Source, IReadOnlyList<MarkdownElement> Blocks)
{
    public MarkdownDocument(IReadOnlyList<MarkdownElement> blocks) : this(string.Empty, blocks)
    {
    }

    public ReadOnlySpan<char> GetSourceSpan(MarkdownElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (element.SourceRange is not { } range)
            throw new InvalidOperationException("The Markdown element does not have a source range.");

        var start = range.Start.GetOffset(Source.Length);
        var end = range.End.GetOffset(Source.Length);
        if (start < 0 || end < start || end > Source.Length)
            throw new InvalidOperationException("The Markdown element source range is outside the document.");
        return Source.AsSpan(start, end - start);
    }

    public ReadOnlySpan<char> GetTextSpan(MarkdownElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (element is MarkdownLiteralElement { Literal: not null } literal) return literal.Literal.AsSpan();
        return element.SourceRange is not null ? GetSourceSpan(element) : ReadOnlySpan<char>.Empty;
    }

    public string GetText(MarkdownElement element) => GetTextSpan(element).ToString();
}