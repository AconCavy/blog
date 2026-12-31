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

        await new SiteGenerator(typeof(Blog.Program).Assembly).GenerateAsync(settings);

        var output = settings.OutputPath;
        Assert.That(File.Exists(System.IO.Path.Combine(output, "index.html")), Is.True);
        Assert.That(File.Exists(System.IO.Path.Combine(output, "page", "2", "index.html")), Is.True);
        Assert.That(File.Exists(System.IO.Path.Combine(output, "posts", "first-post", "index.html")), Is.True);
        Assert.That(File.Exists(System.IO.Path.Combine(output, "posts", "first-post.html")), Is.True);
        Assert.That(File.Exists(System.IO.Path.Combine(output, "tags", "shared", "2", "index.html")), Is.True);
        Assert.That(File.Exists(System.IO.Path.Combine(output, "feed.rss")), Is.True);
        Assert.That(File.Exists(System.IO.Path.Combine(output, "feed.atom")), Is.True);
        Assert.That(File.Exists(System.IO.Path.Combine(output, "sitemap.xml")), Is.True);
        Assert.That(File.ReadAllText(System.IO.Path.Combine(output, "index.html")), Does.Contain("Second Post"));
        Assert.That(File.ReadAllText(System.IO.Path.Combine(output, "feed.atom")), Does.Contain("Second Post"));
        var firstPost = File.ReadAllText(System.IO.Path.Combine(output, "posts", "first-post", "index.html"));
        Assert.That(firstPost, Does.Contain("<strong>body</strong>"));
        Assert.That(firstPost, Does.Contain("src=\"/assets/p.png\""));
    }

    [Test]
    public async Task GenerateAsyncRendersProjectRazorTheme()
    {
        using var directory = new TestDirectory();
        var repositoryRoot =
            System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        var themePath = System.IO.Path.Combine(repositoryRoot, "src", "Blog", "theme");
        directory.WriteFile("settings.json", CreateSettings(themePath, "output", ("Host", "example.test")));
        directory.WriteFile("input/posts/razor-theme.md",
            "---\nTitle: Razor Theme\nPublished: 2026-01-02\nTags: [razor]\n---\nTheme **rendering** check.");
        var settings = SiteSettings.Load(System.IO.Path.Combine(directory.Path, "settings.json"));

        await new SiteGenerator(typeof(Blog.Program).Assembly).GenerateAsync(settings);

        var output = settings.OutputPath;
        var index = File.ReadAllText(System.IO.Path.Combine(output, "index.html"));
        Assert.That(index, Does.Contain("Razor Theme"));
        Assert.That(File.ReadAllText(System.IO.Path.Combine(output, "posts", "razor-theme", "index.html")),
            Does.Contain("<strong>rendering</strong>"));
        Assert.That(File.Exists(System.IO.Path.Combine(output, "tags", "razor", "index.html")), Is.True);
    }

    [Test]
    public void GenerateAsyncRejectsOutputInsideInput()
    {
        using var directory = new TestDirectory();
        CreateSite(directory, outputPath: "input/generated");
        var settings = SiteSettings.Load(System.IO.Path.Combine(directory.Path, "settings.json"));

        Assert.ThrowsAsync<InvalidOperationException>(async () => await new SiteGenerator().GenerateAsync(settings));
    }

    private static void CreateSite(TestDirectory directory, string outputPath = "output")
    {
        var repositoryRoot =
            System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        var themePath = System.IO.Path.Combine(repositoryRoot, "src", "Blog", "theme");
        directory.WriteFile("settings.json", CreateSettings(themePath, outputPath,
            ("Host", "example.test"), ("IndexPageSize", 1), ("TagPageSize", 1), ("FeedSize", 1),
            ("FeedRss", true), ("FeedAtom", true)));
        directory.WriteFile("input/posts/first-post.md",
            "---\nTitle: First Post\nPublished: 2024-01-01\nTags: [shared, first]\n---\nFirst **body** with ![image](./assets/p.png).");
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