namespace Blog.Generator;

public interface IContentConverter
{
    string Convert(string markdown);
}

public sealed record SitePost(
    string Title,
    string Slug,
    string SourcePath,
    string Route,
    DateTimeOffset Published,
    DateTimeOffset? Updated,
    IReadOnlyList<string> Tags,
    string ContentHtml,
    string ExcerptHtml,
    string LeadHtml = "");

public sealed record SiteTag(string Name, string Slug, int Count, string Route = "");
