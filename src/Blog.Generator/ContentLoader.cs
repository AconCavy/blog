using System.Text.Json;
using System.Text.RegularExpressions;
using Blog.Generator.Yaml;

namespace Blog.Generator;

public sealed record LoadedContent(
    string Title,
    string Slug,
    string SourcePath,
    DateTimeOffset Published,
    DateTimeOffset? Updated,
    IReadOnlyList<string> Tags,
    string Lead,
    string Markdown);

public static class ContentLoader
{
    public static IReadOnlyList<LoadedContent> LoadPosts(string inputDirectory)
    {
        var postsDirectory = Path.Combine(inputDirectory, "posts");
        if (!Directory.Exists(postsDirectory)) return Array.Empty<LoadedContent>();

        var posts = new List<LoadedContent>();
        foreach (var path in Directory.EnumerateFiles(postsDirectory, "*.md", SearchOption.AllDirectories)
                     .OrderBy(value => value, StringComparer.OrdinalIgnoreCase))
        {
            if (IsExcluded(path, postsDirectory)) continue;
            var frontMatter = FrontMatterParser.Parse(File.ReadAllText(path));
            var title = frontMatter.Values.GetValueOrDefault("Title") ?? Path.GetFileNameWithoutExtension(path);
            var published = FrontMatterParser.ParseDate(frontMatter.Values.GetValueOrDefault("Published"))
                            ?? File.GetLastWriteTimeUtc(path);
            var updated = FrontMatterParser.ParseDate(frontMatter.Values.GetValueOrDefault("Updated"));
            var slug = Slug.Create(Path.GetFileNameWithoutExtension(path));
            var lead = frontMatter.Values.GetValueOrDefault("Lead") ?? string.Empty;
            posts.Add(new LoadedContent(title, slug, path, published, updated,
                FrontMatterParser.ParseList(frontMatter.Values.GetValueOrDefault("Tags")), lead, frontMatter.Content));
        }

        var duplicate = posts.GroupBy(post => post.Slug, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
            throw new InvalidOperationException($"Multiple posts resolve to the URL slug '{duplicate.Key}'.");
        return posts;
    }

    private static bool IsExcluded(string filePath, string postsDirectory)
    {
        var current = Path.GetDirectoryName(filePath);
        while (current is not null && current.StartsWith(postsDirectory, StringComparison.OrdinalIgnoreCase))
        {
            var settingsPath = Path.Combine(current, "_directory.json");
            if (File.Exists(settingsPath) && IsDirectoryExcluded(settingsPath))
                return true;
            if (string.Equals(current, postsDirectory, StringComparison.OrdinalIgnoreCase)) break;
            current = Path.GetDirectoryName(current);
        }

        return false;
    }

    private static bool IsDirectoryExcluded(string settingsPath)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(settingsPath));
        return document.RootElement.ValueKind == JsonValueKind.Object &&
               document.RootElement.EnumerateObject().Any(property =>
                   string.Equals(property.Name, "Excluded", StringComparison.OrdinalIgnoreCase) &&
                   property.Value.ValueKind == JsonValueKind.True);
    }
}

public static class Slug
{
    public static string Create(string value)
    {
        var characters = value.ToLowerInvariant()
            .Select(character => char.IsAsciiLetterOrDigit(character) ? character : '-').ToArray();
        return Regex.Replace(new string(characters), "-+", "-").Trim('-');
    }
}