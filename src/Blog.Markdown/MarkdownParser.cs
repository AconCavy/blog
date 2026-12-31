using Blog.Markdown.Parsing.Blocks;

namespace Blog.Markdown;

public static class MarkdownParser
{
    public static MarkdownDocument Parse(string source, MarkdownParserOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        options ??= new MarkdownParserOptions();
        var parser = new BlockParser(options.Extensions, options.LegacyCmarkHtmlComments);
        return parser.Parse(source);
    }
}