using System.Globalization;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Blog.Generator.Templating;
using Blog.Markdown;

namespace Blog.Generator;

public sealed class SiteGenerator
{
    private readonly Assembly _templateAssembly;

    public SiteGenerator() : this(Assembly.GetEntryAssembly() ?? typeof(SiteGenerator).Assembly)
    {
    }

    public SiteGenerator(Assembly templateAssembly)
    {
        ArgumentNullException.ThrowIfNull(templateAssembly);
        _templateAssembly = templateAssembly;
    }

    public async Task GenerateAsync(SiteSettings settings, CancellationToken cancellationToken = default)
        => await GenerateAsync(settings, (Type[]?)null, cancellationToken);

    public async Task GenerateAsync(SiteSettings settings, Type[]? updatedTypes,
        CancellationToken cancellationToken = default)
    {
        await using var templateEngine = new TemplateEngine(_templateAssembly, updatedTypes);
        await GenerateAsync(settings, templateEngine, cancellationToken);
    }

    public async Task GenerateAsync(SiteSettings settings, TemplateEngine templateEngine,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(templateEngine);
        if (settings.IndexPageSize < 1) throw new ArgumentOutOfRangeException(nameof(settings.IndexPageSize));
        if (settings.TagPageSize < 1) throw new ArgumentOutOfRangeException(nameof(settings.TagPageSize));
        if (!Directory.Exists(settings.InputPath))
            throw new DirectoryNotFoundException($"Input directory was not found: {settings.InputPath}");

        var inputDirectory = Path.GetFullPath(settings.InputPath);
        var outputDirectory = Path.GetFullPath(settings.OutputPath);
        var themeDirectory = Path.GetFullPath(settings.ThemeDirectory);
        if (IsSameOrChild(outputDirectory, inputDirectory) || IsSameOrChild(outputDirectory, themeDirectory))
        {
            throw new InvalidOperationException(
                "The output directory must not be the input or theme directory, or one of their children.");
        }

        var culture = GetDisplayCulture(settings.DateTimeDisplayCulture);
        var posts = ContentLoader.LoadPosts(inputDirectory)
            .Select(item => CreateSitePost(item))
            .OrderByDescending(post => post.Published)
            .ThenBy(post => post.Title, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var tags = BuildTemplateTags(posts);
        var siteRoutes = new List<(string Route, DateTimeOffset? Updated)>();

        if (Directory.Exists(outputDirectory)) Directory.Delete(outputDirectory, true);
        Directory.CreateDirectory(outputDirectory);
        await CopyTemplateDirectoryAsync(settings.ThemeInputPath, outputDirectory, cancellationToken);
        await CopyTemplateDirectoryAsync(Path.Combine(inputDirectory, "posts", "assets"),
            Path.Combine(outputDirectory, "assets"), cancellationToken);

        foreach (var post in posts)
        {
            var postModel = ToPostModel(post, settings, culture);
            var content = await RenderTemplatePage(templateEngine, settings, "post", post.Title, post.Route,
                new Dictionary<string, object?> { ["post"] = postModel, ["tags"] = tags.Select(ToTagModel).ToArray() },
                description: CreatePostDescription(post, settings.Description));
            await WriteTemplateRouteAsync(outputDirectory, post.Route, content, cancellationToken);
            await WriteTemplateTextAsync(outputDirectory, $"posts/{post.Slug}.html", content, cancellationToken);
            siteRoutes.Add((post.Route, post.Updated ?? post.Published));
        }

        var indexPages = Math.Max(1, (int)Math.Ceiling(posts.Length / (double)settings.IndexPageSize));
        for (var pageNumber = 1; pageNumber <= indexPages; pageNumber++)
        {
            var pagePosts = posts.Skip((pageNumber - 1) * settings.IndexPageSize).Take(settings.IndexPageSize)
                .ToArray();
            var route = pageNumber == 1 ? "/" : $"/page/{pageNumber}/";
            var title = pageNumber == 1 ? "Home" : $"Home - {pageNumber}";
            var pagination = CreatePagination("/", pageNumber, indexPages);
            var model = new Dictionary<string, object?>
            {
                ["posts"] = pagePosts.Select(post => ToPostModel(post, settings, culture)).ToArray(),
                ["tags"] = tags.Select(ToTagModel).ToArray(),
                ["pagination"] = pagination
            };
            var content = await RenderTemplatePage(templateEngine, settings, "index", title, route, model, pageNumber,
                indexPages);
            await WriteTemplateRouteAsync(outputDirectory, route, content, cancellationToken);
            if (pageNumber > 1)
                await WriteTemplateTextAsync(outputDirectory, $"page/{pageNumber}.html", content, cancellationToken);
            siteRoutes.Add((route, null));
        }

        var yearGroups = posts.GroupBy(post => post.Published.Year)
            .OrderByDescending(group => group.Key)
            .Select(group => new Dictionary<string, object?>
            {
                ["year"] = group.Key,
                ["posts"] = group.Select(post => ToPostModel(post, settings, culture)).ToArray()
            }).ToArray();
        var postsContent = await RenderTemplatePage(templateEngine, settings, "posts", "Posts", "/posts/",
            new Dictionary<string, object?>
            {
                ["years"] = yearGroups,
                ["posts"] = posts.Select(post => ToPostModel(post, settings, culture)).ToArray(),
                ["tags"] = tags.Select(ToTagModel).ToArray()
            });
        await WriteTemplateRouteAsync(outputDirectory, "/posts/", postsContent, cancellationToken);
        await WriteTemplateTextAsync(outputDirectory, "posts.html", postsContent, cancellationToken);
        siteRoutes.Add(("/posts/", null));

        var tagIndexContent = await RenderTemplatePage(templateEngine, settings, "tags", "Tags", "/tags/",
            new Dictionary<string, object?> { ["tags"] = tags.Select(ToTagModel).ToArray() });
        await WriteTemplateRouteAsync(outputDirectory, "/tags/", tagIndexContent, cancellationToken);
        await WriteTemplateTextAsync(outputDirectory, "tags.html", tagIndexContent, cancellationToken);
        siteRoutes.Add(("/tags/", null));

        foreach (var tag in tags)
        {
            var taggedPosts = posts.Where(post => post.Tags.Contains(tag.Name, StringComparer.OrdinalIgnoreCase))
                .ToArray();
            var tagPages = Math.Max(1, (int)Math.Ceiling(taggedPosts.Length / (double)settings.TagPageSize));
            for (var pageNumber = 1; pageNumber <= tagPages; pageNumber++)
            {
                var pagePosts = taggedPosts.Skip((pageNumber - 1) * settings.TagPageSize).Take(settings.TagPageSize)
                    .ToArray();
                var route = pageNumber == 1 ? $"/tags/{tag.Slug}/" : $"/tags/{tag.Slug}/{pageNumber}/";
                var title = pageNumber == 1 ? tag.Name : $"{tag.Name} - {pageNumber}";
                var model = new Dictionary<string, object?>
                {
                    ["tag"] = ToTagModel(tag),
                    ["posts"] = pagePosts.Select(post => ToPostModel(post, settings, culture)).ToArray(),
                    ["tags"] = tags.Select(ToTagModel).ToArray(),
                    ["pagination"] = CreatePagination($"/tags/{tag.Slug}/", pageNumber, tagPages)
                };
                var content = await RenderTemplatePage(templateEngine, settings, "tag", title, route, model, pageNumber,
                    tagPages);
                await WriteTemplateRouteAsync(outputDirectory, route, content, cancellationToken);
                var alias = pageNumber == 1 ? $"tags/{tag.Slug}.html" : $"tags/{tag.Slug}/{pageNumber}.html";
                await WriteTemplateTextAsync(outputDirectory, alias, content, cancellationToken);
                siteRoutes.Add((route, null));
            }
        }

        await WriteTemplateFeedsAsync(outputDirectory, settings, posts, cancellationToken);
        await WriteTemplateSitemapAsync(outputDirectory, settings, siteRoutes, posts, cancellationToken);
    }

    private static SitePost CreateSitePost(LoadedContent item)
    {
        var renderer = new MarkdownHtmlRenderer();
        var renderOptions = new MarkdownHtmlRendererOptions(UrlResolver: ResolveAssetUrl);
        var document = MarkdownParser.Parse(item.Markdown);
        var excerpt = document.Blocks.FirstOrDefault(block => block.Type == MarkdownElementType.Paragraph);
        var excerptHtml = excerpt is null
            ? renderer.Render(document, renderOptions)
            : renderer.Render(new MarkdownDocument(document.Source, [excerpt]), renderOptions);
        return new SitePost(
            item.Title,
            item.Slug,
            item.SourcePath,
            $"/posts/{item.Slug}/",
            item.Published,
            item.Updated,
            item.Tags,
            renderer.Render(document, renderOptions),
            excerptHtml,
            string.IsNullOrWhiteSpace(item.Lead)
                ? string.Empty
                : renderer.Render(MarkdownParser.Parse(item.Lead), renderOptions));
    }

    private static string ResolveAssetUrl(string url)
    {
        if (url.StartsWith("./assets/", StringComparison.OrdinalIgnoreCase)) return "/assets/" + url[9..];
        if (url.StartsWith("assets/", StringComparison.OrdinalIgnoreCase)) return "/assets/" + url[7..];
        return url;
    }

    private static string CreatePostDescription(SitePost post, string fallback)
    {
        var source = string.IsNullOrWhiteSpace(post.LeadHtml) ? post.ExcerptHtml : post.LeadHtml;
        var text = WebUtility.HtmlDecode(Regex.Replace(source, "<[^>]*>", " "));
        text = Regex.Replace(text, @"\s+", " ").Trim();
        return text.Length == 0 ? fallback : text;
    }

    private static string ToAbsoluteUrl(string baseUrl, string route) =>
        new Uri(new Uri(baseUrl.TrimEnd('/') + "/", UriKind.Absolute), route.TrimStart('/')).AbsoluteUri;

    private static IReadOnlyList<SiteTag> BuildTemplateTags(IEnumerable<SitePost> posts) => posts
        .SelectMany(post => post.Tags)
        .GroupBy(tag => tag.Trim(), StringComparer.OrdinalIgnoreCase)
        .Where(group => group.Key.Length > 0)
        .Select(group => new SiteTag(group.First(), Slug.Create(group.First()), group.Count(),
            $"/tags/{Slug.Create(group.First())}/"))
        .Where(tag => tag.Slug.Length > 0)
        .OrderByDescending(tag => tag.Count)
        .ThenBy(tag => tag.Name, StringComparer.OrdinalIgnoreCase)
        .ToArray();

    private static IReadOnlyDictionary<string, object?> ToPostModel(SitePost post, SiteSettings settings,
        CultureInfo culture) =>
        new Dictionary<string, object?>
        {
            ["title"] = post.Title,
            ["slug"] = post.Slug,
            ["route"] = post.Route,
            ["published"] = post.Published.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["publishedDisplay"] = post.Published.ToString(settings.DateFormat, culture),
            ["updated"] = post.Updated?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            ["updatedDisplay"] = post.Updated?.ToString(settings.DateFormat, culture) ?? string.Empty,
            ["year"] = post.Published.Year,
            ["contentHtml"] = post.ContentHtml,
            ["excerptHtml"] = post.ExcerptHtml,
            ["leadHtml"] = post.LeadHtml,
            ["hasTags"] = post.Tags.Any(tag => Slug.Create(tag).Length > 0),
            ["tags"] = post.Tags.Select(tag => new Dictionary<string, object?>
            {
                ["name"] = tag,
                ["slug"] = Slug.Create(tag),
                ["route"] = $"/tags/{Slug.Create(tag)}/"
            }).Where(tag => tag["slug"] is string slug && slug.Length > 0).ToArray()
        };

    private static IReadOnlyDictionary<string, object?> ToTagModel(SiteTag tag) => new Dictionary<string, object?>
    {
        ["name"] = tag.Name,
        ["slug"] = tag.Slug,
        ["count"] = tag.Count,
        ["route"] = tag.Route
    };

    private static IReadOnlyDictionary<string, object?> CreatePagination(string rootRoute, int pageNumber,
        int totalPages)
    {
        string RouteFor(int number) => number == 1 ? rootRoute :
            rootRoute == "/" ? $"/page/{number}/" : $"{rootRoute.TrimEnd('/')}/{number}/";

        return new Dictionary<string, object?>
        {
            ["pageNumber"] = pageNumber,
            ["totalPages"] = totalPages,
            ["hasNewer"] = pageNumber > 1,
            ["newerUrl"] = pageNumber > 1 ? RouteFor(pageNumber - 1) : string.Empty,
            ["hasOlder"] = pageNumber < totalPages,
            ["olderUrl"] = pageNumber < totalPages ? RouteFor(pageNumber + 1) : string.Empty
        };
    }

    private static async Task<string> RenderTemplatePage(
        TemplateEngine engine,
        SiteSettings settings,
        string templateName,
        string title,
        string route,
        IReadOnlyDictionary<string, object?> data,
        int pageNumber = 1,
        int totalPages = 1,
        string? description = null)
    {
        var page = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
        {
            ["title"] = title,
            ["pageTitle"] = $"{settings.SiteTitle} - {title}",
            ["route"] = route,
            ["canonicalUrl"] = ToAbsoluteUrl(settings.BaseUrl, route),
            ["socialImageUrl"] = ToAbsoluteUrl(settings.BaseUrl, "/assets/images/icon.webp"),
            ["description"] = description ?? settings.Description,
            ["ogType"] = templateName == "post" ? "article" : "website",
            ["isArticle"] = templateName == "post",
            ["kind"] = templateName,
            ["pageNumber"] = pageNumber,
            ["totalPages"] = totalPages
        };
        foreach (var item in data) page[item.Key] = item.Value;
        var model = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
        {
            ["site"] = settings.ToTemplateValues(),
            ["page"] = page
        };
        foreach (var item in page) model[item.Key] = item.Value;
        var content = await engine.RenderAsync(templateName, model);
        model["content"] = content;
        return await engine.RenderAsync("_layout", model);
    }

    private static CultureInfo GetDisplayCulture(string name)
    {
        try { return CultureInfo.GetCultureInfo(name); }
        catch (CultureNotFoundException) { return CultureInfo.InvariantCulture; }
    }

    private static bool IsSameOrChild(string path, string parent)
    {
        var normalizedParent =
            Path.GetFullPath(parent).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return string.Equals(path.TrimEnd(Path.DirectorySeparatorChar), parent.TrimEnd(Path.DirectorySeparatorChar),
                   StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith(normalizedParent, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task WriteTemplateFeedsAsync(
        string outputDirectory,
        SiteSettings settings,
        IReadOnlyList<SitePost> posts,
        CancellationToken cancellationToken)
    {
        var siteUri = new Uri(settings.BaseUrl.TrimEnd('/') + "/");
        var feedPosts = posts.Take(settings.FeedSize).ToArray();
        if (settings.FeedRss)
        {
            var rss = new XElement("rss", new XAttribute("version", "2.0"),
                new XElement("channel",
                    new XElement("title", settings.SiteTitle),
                    new XElement("link", siteUri),
                    new XElement("description", settings.Description),
                    feedPosts.Select(post => new XElement("item",
                        new XElement("title", post.Title),
                        new XElement("link", new Uri(siteUri, post.Route.TrimStart('/'))),
                        new XElement("guid", new XAttribute("isPermaLink", "true"),
                            new Uri(siteUri, post.Route.TrimStart('/'))),
                        new XElement("pubDate", post.Published.ToString("r", CultureInfo.InvariantCulture)),
                        new XElement("description", post.ExcerptHtml)))));
            await WriteTemplateTextAsync(outputDirectory, "feed.rss",
                new XDocument(new XDeclaration("1.0", "utf-8", null), rss).ToString(), cancellationToken);
        }

        if (!settings.FeedAtom) return;
        XNamespace atom = "http://www.w3.org/2005/Atom";
        var updated = feedPosts.Select(post => post.Updated ?? post.Published).DefaultIfEmpty(DateTimeOffset.UtcNow)
            .Max();
        var feed = new XElement(atom + "feed",
            new XElement(atom + "title", settings.SiteTitle),
            new XElement(atom + "id", siteUri),
            new XElement(atom + "updated", updated.ToString("O", CultureInfo.InvariantCulture)),
            new XElement(atom + "link", new XAttribute("href", siteUri)),
            feedPosts.Select(post => new XElement(atom + "entry",
                new XElement(atom + "title", post.Title),
                new XElement(atom + "id", new Uri(siteUri, post.Route.TrimStart('/'))),
                new XElement(atom + "link", new XAttribute("href", new Uri(siteUri, post.Route.TrimStart('/')))),
                new XElement(atom + "published", post.Published.ToString("O", CultureInfo.InvariantCulture)),
                new XElement(atom + "updated",
                    (post.Updated ?? post.Published).ToString("O", CultureInfo.InvariantCulture)),
                new XElement(atom + "summary", new XAttribute("type", "html"), post.ExcerptHtml))));
        await WriteTemplateTextAsync(outputDirectory, "feed.atom",
            new XDocument(new XDeclaration("1.0", "utf-8", null), feed).ToString(), cancellationToken);
    }

    private static async Task WriteTemplateSitemapAsync(
        string outputDirectory,
        SiteSettings settings,
        IEnumerable<(string Route, DateTimeOffset? Updated)> routes,
        IEnumerable<SitePost> posts,
        CancellationToken cancellationToken)
    {
        XNamespace sitemap = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var siteUri = new Uri(settings.BaseUrl.TrimEnd('/') + "/");
        var urls = routes.Select(route => (route.Route, route.Updated))
            .Concat(
                posts.Select(post => (post.Route, Updated: (DateTimeOffset?)(post.Updated ?? post.Published))))
            .DistinctBy(item => item.Route)
            .Select(item => new XElement(sitemap + "url",
                new XElement(sitemap + "loc", new Uri(siteUri, item.Route.TrimStart('/')).ToString()),
                item.Updated is { } updated
                    ? new XElement(sitemap + "lastmod", updated.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                    : null));
        var document = new XDocument(new XDeclaration("1.0", "utf-8", null), new XElement(sitemap + "urlset", urls));
        await WriteTemplateTextAsync(outputDirectory, "sitemap.xml", document.ToString(), cancellationToken);
    }

    private static async Task WriteTemplateRouteAsync(string outputDirectory, string route, string content,
        CancellationToken cancellationToken)
    {
        var relativePath = route.Trim('/').Replace('/', Path.DirectorySeparatorChar);
        var filePath = relativePath.Length == 0 ? "index.html" : Path.Combine(relativePath, "index.html");
        await WriteTemplateTextAsync(outputDirectory, filePath, content, cancellationToken);
    }

    private static async Task WriteTemplateTextAsync(string outputDirectory, string relativePath, string content,
        CancellationToken cancellationToken)
    {
        var destination = Path.Combine(outputDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        await File.WriteAllTextAsync(destination, content, new UTF8Encoding(false),
            cancellationToken);
    }

    private static async Task CopyTemplateDirectoryAsync(string sourceDirectory, string destinationDirectory,
        CancellationToken cancellationToken)
    {
        if (!Directory.Exists(sourceDirectory)) return;
        var sourceRoot = Path.GetFullPath(sourceDirectory);
        foreach (var file in Directory.EnumerateFiles(sourceRoot, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relativePath = Path.GetRelativePath(sourceRoot, file);
            var destination = Path.Combine(destinationDirectory, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            await using var source = File.OpenRead(file);
            await using var target = File.Create(destination);
            await source.CopyToAsync(target, cancellationToken);
        }
    }
}