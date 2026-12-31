using System.Text.Json;
using Blog.Generator;

namespace Blog.Generator.Tests;

public sealed class SiteGeneratorTests
{
    [Test]
    public async Task GenerateAsyncWritesPagedPostsTagsFeedsAndSitemap()
    {
        using var directory = new TestDirectory();
        CreateSite(directory);
        var settings = SiteSettings.Load(System.IO.Path.Combine(directory.Path, "settings.json"));

        await new SiteGenerator(typeof(SiteGeneratorTests).Assembly).GenerateAsync(settings);

        var output = settings.OutputPath;
        Assert.That(File.Exists(System.IO.Path.Combine(output, "index.html")), Is.True);
        Assert.That(File.Exists(System.IO.Path.Combine(output, "page", "2", "index.html")), Is.True);
        Assert.That(File.Exists(System.IO.Path.Combine(output, "posts", "first-post", "index.html")), Is.True);
        Assert.That(File.Exists(System.IO.Path.Combine(output, "posts", "first-post.html")), Is.True);
        Assert.That(File.Exists(System.IO.Path.Combine(output, "tags", "shared", "2", "index.html")), Is.True);
        Assert.That(File.Exists(System.IO.Path.Combine(output, "feed.rss")), Is.True);
        Assert.That(File.Exists(System.IO.Path.Combine(output, "feed.atom")), Is.True);
        Assert.That(File.Exists(System.IO.Path.Combine(output, "sitemap.xml")), Is.True);
        Assert.That(File.Exists(System.IO.Path.Combine(output, "assets", "test-theme.txt")), Is.True);
        Assert.That(File.ReadAllText(System.IO.Path.Combine(output, "index.html")), Does.Contain("Second Post"));
        var index = File.ReadAllText(System.IO.Path.Combine(output, "index.html"));
        Assert.That(index, Does.Contain("http-equiv=\"Content-Security-Policy\""));
        Assert.That(index, Does.Contain("<link rel=\"canonical\" href=\"https://example.test/\">"));
        Assert.That(index, Does.Contain("<meta property=\"og:type\" content=\"website\">"));
        Assert.That(File.ReadAllText(System.IO.Path.Combine(output, "feed.atom")), Does.Contain("Second Post"));
        var firstPost = File.ReadAllText(System.IO.Path.Combine(output, "posts", "first-post", "index.html"));
        Assert.That(firstPost, Does.Contain("<strong>body</strong>"));
        Assert.That(firstPost, Does.Contain("src=\"/assets/p.png\""));
        Assert.That(firstPost, Does.Contain("<meta property=\"og:type\" content=\"article\">"));
        Assert.That(firstPost, Does.Contain("<meta property=\"og:url\" content=\"https://example.test/posts/first-post/\">"));
        Assert.That(firstPost, Does.Contain("<meta property=\"article:published_time\" content=\"2024-01-01\">"));
        Assert.That(firstPost, Does.Contain("<meta name=\"description\" content=\"First post &amp; details.\">"));
        Assert.That(firstPost, Does.Contain("<meta property=\"article:tag\" content=\"shared\">"));
    }

    [Test]
    public async Task GenerateAsyncRendersCompiledTestViewsAndCopiesThemeAssets()
    {
        using var directory = new TestDirectory();
        directory.WriteFile("settings.json", CreateSettings("theme", "output", ("Host", "example.test")));
        directory.WriteFile("input/posts/razor-theme.md",
            "---\nTitle: Razor Theme\nPublished: 2026-01-02\nTags: [razor]\n---\nTheme **rendering** check.");
        directory.WriteFile("theme/input/assets/theme-marker.txt", "fixture theme asset");
        var settings = SiteSettings.Load(System.IO.Path.Combine(directory.Path, "settings.json"));

        await new SiteGenerator(typeof(SiteGeneratorTests).Assembly).GenerateAsync(settings);

        var output = settings.OutputPath;
        var index = File.ReadAllText(System.IO.Path.Combine(output, "index.html"));
        Assert.That(index, Does.Contain("Razor Theme"));
        var article = File.ReadAllText(System.IO.Path.Combine(output, "posts", "razor-theme", "index.html"));
        Assert.That(article, Does.Contain("<strong>rendering</strong>"));
        Assert.That(article, Does.Contain("<meta name=\"twitter:card\" content=\"summary\">"));
        Assert.That(article, Does.Contain("<meta property=\"og:image\" content=\"https://example.test/assets/images/icon.webp\">"));
        Assert.That(File.Exists(System.IO.Path.Combine(output, "tags", "razor", "index.html")), Is.True);
        Assert.That(File.ReadAllText(System.IO.Path.Combine(output, "assets", "theme-marker.txt")),
            Is.EqualTo("fixture theme asset"));
    }

    [Test]
    public void GenerateAsyncRejectsOutputInsideInput()
    {
        using var directory = new TestDirectory();
        CreateSite(directory, outputPath: "input/generated");
        var settings = SiteSettings.Load(System.IO.Path.Combine(directory.Path, "settings.json"));

        Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new SiteGenerator(typeof(SiteGeneratorTests).Assembly).GenerateAsync(settings));
    }

    private static void CreateSite(TestDirectory directory, string outputPath = "output")
    {
        directory.WriteFile("settings.json", CreateSettings("theme", outputPath,
            ("Host", "example.test"), ("IndexPageSize", 1), ("TagPageSize", 1), ("FeedSize", 1),
            ("FeedRss", true), ("FeedAtom", true)));
        directory.WriteFile("theme/input/assets/test-theme.txt", "test theme asset");
        directory.WriteFile("input/posts/first-post.md",
            "---\nTitle: First Post\nPublished: 2024-01-01\nTags: [shared, first]\nLead: First **post** & details.\n---\nFirst **body** with ![image](./assets/p.png).");
        directory.WriteFile("input/posts/second-post.md",
            "---\nTitle: Second Post\nPublished: 2024-02-01\nTags: [shared]\n---\nSecond body.");
    }

    private static string CreateSettings(string themePath, string outputPath,
        params (string Key, object Value)[] additionalSettings)
    {
        var site = new Dictionary<string, object?>
        {
            ["ThemePath"] = themePath, ["InputPath"] = "input", ["OutputPath"] = outputPath
        };
        foreach (var (key, value) in additionalSettings) site[key] = value;
        return JsonSerializer.Serialize(new Dictionary<string, object?> { ["Site"] = site });
    }
}