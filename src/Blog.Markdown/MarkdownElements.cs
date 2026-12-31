namespace Blog.Markdown;

public enum MarkdownElementType
{
    Paragraph,
    Heading,
    ThematicBreak,
    CodeBlock,
    HtmlBlock,
    BlockQuote,
    List,
    ListItem,
    Table,
    TableRow,
    TableCell,
    Text,
    CodeSpan,
    Emphasis,
    Strong,
    Strikethrough,
    Link,
    Image,
    HtmlInline,
    SoftLineBreak,
    HardLineBreak,
    TaskMarker
}

public enum MarkdownAlignment
{
    None,
    Left,
    Center,
    Right
}

public abstract record MarkdownElement
{
    protected MarkdownElement(MarkdownElementType type, IReadOnlyList<MarkdownElement>? children = null,
        Range? sourceRange = null)
    {
        Type = type;
        Children = children ?? [];
        SourceRange = sourceRange;
    }

    public MarkdownElementType Type { get; }
    public IReadOnlyList<MarkdownElement> Children { get; init; }
    public Range? SourceRange { get; init; }
}

public abstract record MarkdownLiteralElement : MarkdownElement
{
    protected MarkdownLiteralElement(MarkdownElementType type, string? literal, Range? sourceRange = null)
        : base(type, sourceRange: sourceRange)
    {
        Literal = literal;
    }

    public string? Literal { get; init; }
}

public sealed record ParagraphElement : MarkdownElement
{
    public ParagraphElement(IReadOnlyList<MarkdownElement> children, Range? sourceRange = null)
        : base(MarkdownElementType.Paragraph, children, sourceRange)
    {
    }
}

public sealed record HeadingElement : MarkdownElement
{
    public HeadingElement(IReadOnlyList<MarkdownElement> children, int level, Range? sourceRange = null)
        : base(MarkdownElementType.Heading, children, sourceRange)
    {
        Level = level;
    }

    public int Level { get; init; }
}

public sealed record ThematicBreakElement(Range? SourceRange = null)
    : MarkdownElement(MarkdownElementType.ThematicBreak, sourceRange: SourceRange);

public sealed record CodeBlockElement : MarkdownLiteralElement
{
    public CodeBlockElement(string? literal = null, string? info = null, Range? sourceRange = null)
        : base(MarkdownElementType.CodeBlock, literal, sourceRange)
    {
        Info = info;
    }

    public string? Info { get; init; }
}

public sealed record HtmlBlockElement(string? Literal = null, Range? SourceRange = null)
    : MarkdownLiteralElement(MarkdownElementType.HtmlBlock, Literal, SourceRange);

public sealed record BlockQuoteElement : MarkdownElement
{
    public BlockQuoteElement(IReadOnlyList<MarkdownElement> children, Range? sourceRange = null)
        : base(MarkdownElementType.BlockQuote, children, sourceRange)
    {
    }
}

public sealed record ListElement : MarkdownElement
{
    public ListElement(IReadOnlyList<MarkdownElement> children, bool isOrdered = false, int start = 1,
        bool isTight = true, Range? sourceRange = null)
        : base(MarkdownElementType.List, children, sourceRange)
    {
        IsOrdered = isOrdered;
        Start = start;
        IsTight = isTight;
    }

    public bool IsOrdered { get; init; }
    public int Start { get; init; }
    public bool IsTight { get; init; }
}

public sealed record ListItemElement : MarkdownElement
{
    public ListItemElement(IReadOnlyList<MarkdownElement> children, bool isTask = false, bool? isChecked = null,
        Range? sourceRange = null)
        : base(MarkdownElementType.ListItem, children, sourceRange)
    {
        IsTask = isTask;
        IsChecked = isChecked;
    }

    public bool IsTask { get; init; }
    public bool? IsChecked { get; init; }
}

public sealed record TableElement : MarkdownElement
{
    public TableElement(IReadOnlyList<MarkdownElement> rows, IReadOnlyList<MarkdownAlignment>? alignments = null,
        Range? sourceRange = null) : base(MarkdownElementType.Table, rows, sourceRange)
    {
        Alignments = alignments;
    }

    public IReadOnlyList<MarkdownAlignment>? Alignments { get; init; }
}

public sealed record TableRowElement(IReadOnlyList<MarkdownElement> cells, Range? sourceRange = null)
    : MarkdownElement(MarkdownElementType.TableRow, cells, sourceRange);

public sealed record TableCellElement : MarkdownElement
{
    public TableCellElement(IReadOnlyList<MarkdownElement> children, Range? sourceRange = null)
        : base(MarkdownElementType.TableCell, children, sourceRange)
    {
    }
}

public sealed record TextElement(string? Literal = null, Range? SourceRange = null)
    : MarkdownLiteralElement(MarkdownElementType.Text, Literal, SourceRange);

public sealed record CodeSpanElement(string? Literal = null, Range? SourceRange = null)
    : MarkdownLiteralElement(MarkdownElementType.CodeSpan, Literal, SourceRange);

public sealed record EmphasisElement(IReadOnlyList<MarkdownElement> Children, Range? SourceRange = null)
    : MarkdownElement(MarkdownElementType.Emphasis, Children, SourceRange);

public sealed record StrongElement(IReadOnlyList<MarkdownElement> Children, Range? SourceRange = null)
    : MarkdownElement(MarkdownElementType.Strong, Children, SourceRange);

public sealed record StrikethroughElement(IReadOnlyList<MarkdownElement> Children, Range? SourceRange = null)
    : MarkdownElement(MarkdownElementType.Strikethrough, Children, SourceRange);

public sealed record LinkElement : MarkdownElement
{
    public LinkElement(IReadOnlyList<MarkdownElement> children, string url, string? title = null,
        Range? sourceRange = null) : base(MarkdownElementType.Link, children, sourceRange)
    {
        Url = url;
        Title = title;
    }

    public string Url { get; init; }
    public string? Title { get; init; }
}

public sealed record ImageElement : MarkdownElement
{
    public ImageElement(IReadOnlyList<MarkdownElement> children, string url, string? title = null,
        Range? sourceRange = null) : base(MarkdownElementType.Image, children, sourceRange)
    {
        Url = url;
        Title = title;
    }

    public string Url { get; init; }
    public string? Title { get; init; }
}

public sealed record HtmlInlineElement(string? Literal = null, Range? SourceRange = null)
    : MarkdownLiteralElement(MarkdownElementType.HtmlInline, Literal, SourceRange);

public sealed record SoftLineBreakElement(Range? SourceRange = null)
    : MarkdownElement(MarkdownElementType.SoftLineBreak, sourceRange: SourceRange);

public sealed record HardLineBreakElement(Range? SourceRange = null)
    : MarkdownElement(MarkdownElementType.HardLineBreak, sourceRange: SourceRange);

public sealed record TaskMarkerElement(bool? IsChecked = null, Range? SourceRange = null)
    : MarkdownElement(MarkdownElementType.TaskMarker, sourceRange: SourceRange);