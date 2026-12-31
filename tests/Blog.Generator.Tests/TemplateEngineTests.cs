using Blog.Generator.Templating;

namespace Blog.Generator.Tests;

public sealed class TemplateEngineTests
{
    [Test]
    public void RenderUsesCompiledRazorViewsWithEncodingAndExplicitRawHtml()
    {
        using var engine = new TemplateEngine(typeof(TemplateEngineTests).Assembly);
        var model = new Dictionary<string, object?>
        {
            ["page"] = new Dictionary<string, object?>
            {
                ["description"] = "Test description",
                ["canonicalUrl"] = "https://example.test/posts/test/",
                ["socialImageUrl"] = "https://example.test/image.png",
                ["ogType"] = "article",
                ["isArticle"] = true
            },
            ["post"] = new Dictionary<string, object?>
            {
                ["title"] = "<title>",
                ["published"] = "2026-01-02",
                ["updated"] = null,
                ["publishedDisplay"] = "January 2, 2026",
                ["hasTags"] = true,
                ["tags"] = new[]
                {
                    new Dictionary<string, object?> { ["name"] = "tag & one", ["route"] = "/tags/tag/" }
                },
                ["contentHtml"] = "<p><b>trusted</b></p>"
            }
        };

        var result = engine.Render("post", model);

        Assert.That(result, Does.Contain("<h1>&lt;title&gt;</h1>"));
        Assert.That(result, Does.Contain("<a href=\"/tags/tag/\">tag &amp; one</a>"));
        Assert.That(result, Does.Contain("<p><b>trusted</b></p>"));
    }

    [Test]
    public void RenderSupportsCompiledRazorLoopsConditionsNestedModelsAndPartials()
    {
        using var engine = new TemplateEngine(typeof(TemplateEngineTests).Assembly);
        var model = new Dictionary<string, object?>
        {
            ["page"] =
                new Dictionary<string, object?>
                {
                    ["title"] = "Home",
                    ["description"] = "Test description",
                    ["canonicalUrl"] = "https://example.test/",
                    ["socialImageUrl"] = "https://example.test/image.png",
                    ["ogType"] = "website",
                    ["isArticle"] = false
                },
            ["posts"] = new[]
            {
                new Dictionary<string, object?>
                {
                    ["title"] = "First Post",
                    ["route"] = "/posts/first/",
                    ["published"] = "2026-01-02",
                    ["publishedDisplay"] = "January 2, 2026",
                    ["leadHtml"] = "",
                    ["excerptHtml"] = "<p>First excerpt</p>",
                    ["hasTags"] = false,
                    ["tags"] = Array.Empty<object>()
                }
            },
            ["tags"] = new[]
            {
                new Dictionary<string, object?>
                {
                    ["name"] = "sample", ["count"] = 1, ["route"] = "/tags/sample/"
                }
            },
            ["pagination"] = new Dictionary<string, object?>
            {
                ["totalPages"] = 1,
                ["hasNewer"] = false,
                ["hasOlder"] = false
            }
        };

        var result = engine.Render("index", model);

        Assert.That(result, Does.Contain("<h1 id=\"home-title\">Home</h1>"));
        Assert.That(result, Does.Contain("First Post"));
        Assert.That(result, Does.Contain("<p>First excerpt</p>"));
    }

    [Test]
    public void RenderReportsMissingCompiledViewsAndRejectsPathsOutsideTemplateDirectory()
    {
        using var engine = new TemplateEngine(typeof(TemplateEngineTests).Assembly);

        Assert.Throws<FileNotFoundException>(() => engine.Render("missing", new Dictionary<string, object?>()));
        Assert.Throws<InvalidOperationException>(() => engine.Render("../outside", new Dictionary<string, object?>()));
    }
}