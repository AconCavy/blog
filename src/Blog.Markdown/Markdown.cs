namespace Blog.Markdown;

public sealed record MarkdownDocument(string Html)
{
    public string ToHtml() => Html;
}

public static class Markdown
{
    public static string ToHtml(string source) => MarkdownParser.Parse(source).ToHtml();
}

public static class HtmlRenderer
{
    public static string Encode(string value) => System.Net.WebUtility.HtmlEncode(value);
}
