using Blog.Generator;

namespace Blog.Generator.Tests;

public sealed class SiteGeneratorTests
{
    [Test]
    public async Task GenerateAsyncWritesPagedPostsTagsFeedsAndSitemap()
    {
        using var directory = new TestDirectory();
        CreateSite(directory);
        var settings = SiteSettings.Load(System.IO.Path.Combine(directory.Path, "settings.yml"));

        await new SiteGenerator().GenerateAsync(settings);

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
    public void GenerateAsyncRejectsOutputInsideInput()
    {
        using var directory = new TestDirectory();
        CreateSite(directory, outputPath: "input/generated");
        var settings = SiteSettings.Load(System.IO.Path.Combine(directory.Path, "settings.yml"));

        Assert.ThrowsAsync<InvalidOperationException>(async () => await new SiteGenerator().GenerateAsync(settings));
    }

    private static void CreateSite(TestDirectory directory, string outputPath = "output")
    {
        directory.WriteFile("settings.yml",
            $"ThemePath: theme\nInputPath: input\nOutputPath: {outputPath}\nHost: example.test\nIndexPageSize: 1\nTagPageSize: 1\nFeedSize: 1\nFeedRss: true\nFeedAtom: true");
        directory.WriteFile("theme/templates/_layout.html",
            "<html><title>{{page.pageTitle}}</title><main>{{{content}}}</main></html>");
        directory.WriteFile("theme/templates/_post-preview.html", "{{title}};");
        directory.WriteFile("theme/templates/_pagination.html",
            "{{#hasNewer}}N{{/hasNewer}}{{#hasOlder}}O{{/hasOlder}}");
        directory.WriteFile("theme/templates/index.html", "{{#posts}}{{title}}:{{route}};{{/posts}}{{>_pagination}}");
        directory.WriteFile("theme/templates/post.html", "{{{post.contentHtml}}}");
        directory.WriteFile("theme/templates/posts.html",
            "{{#years}}{{year}}:{{#posts}}{{title}};{{/posts}}{{/years}}");
        directory.WriteFile("theme/templates/tags.html", "{{#tags}}{{name}};{{/tags}}");
        directory.WriteFile("theme/templates/tag.html", "{{tag.name}}:{{#posts}}{{title}};{{/posts}}{{>_pagination}}");
        directory.WriteFile("input/posts/first-post.md",
            "---\nTitle: First Post\nPublished: 2024-01-01\nTags: [shared, first]\n---\nFirst **body** with ![image](./assets/p.png).");
        directory.WriteFile("input/posts/second-post.md",
            "---\nTitle: Second Post\nPublished: 2024-02-01\nTags: [shared]\n---\nSecond body.");
    }
}