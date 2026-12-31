namespace Blog.Markdown.Parsing.Inlines;

internal static class InlineMarkdownParser
{
    internal static IReadOnlyList<MarkdownElement> Parse(string source, MarkdownExtensions extensions,
        IReadOnlyDictionary<string, (string Url, string? Title)>? references = null, int sourceOffset = -1)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new InternalParser(source.Replace('\0', '\uFFFD'), extensions, references,
            allowMalformedHtmlComments: false, sourceOffset).Parse();
    }

    internal static IReadOnlyList<MarkdownElement> ParseLegacyCmark(string source, MarkdownExtensions extensions,
        IReadOnlyDictionary<string, (string Url, string? Title)>? references = null, int sourceOffset = -1)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new InternalParser(source.Replace('\0', '\uFFFD'), extensions, references,
            allowMalformedHtmlComments: true, sourceOffset).Parse();
    }

    internal static string NormalizeReference(string label) => InternalParser.NormalizeReference(label);

    internal static string DecodeEntity(string entity) => InternalParser.DecodeEntity(entity);
}