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

public sealed record MarkdownElement(
    MarkdownElementType Type,
    IReadOnlyList<MarkdownElement> Children,
    string Text = "",
    string? Url = null,
    string? Title = null,
    int Level = 0,
    bool IsOrdered = false,
    int Start = 1,
    bool IsTight = true,
    bool IsTask = false,
    bool? IsChecked = null,
    bool IsHeader = false,
    IReadOnlyList<MarkdownAlignment>? Alignments = null);

public sealed record MarkdownDocument(IReadOnlyList<MarkdownElement> Blocks);