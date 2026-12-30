using Blog.Generator;

namespace Blog.Generator.Tests;

public sealed class TemplateEngineTests
{
    [Test]
    public void RenderEncodesVariablesAndAllowsRawHtml()
    {
        using var directory = new TestDirectory();
        directory.WriteFile("templates/page.html", "{{value}}|{{{value}}}|{{&value}}");
        var engine = new TemplateEngine(System.IO.Path.Combine(directory.Path, "templates"));

        var result = engine.Render("page", new Dictionary<string, object?> { ["value"] = "<b>" });

        Assert.That(result, Is.EqualTo("&lt;b&gt;|<b>|<b>"));
    }

    [Test]
    public void RenderSupportsListsTruthinessInversionDottedNamesAndPartials()
    {
        using var directory = new TestDirectory();
        directory.WriteFile("templates/page.html", "{{site.name}}:{{#items}}{{.}},{{/items}}{{#enabled}}yes{{/enabled}}{{^missing}}empty{{/missing}}{{>part}}");
        directory.WriteFile("templates/part.html", "{{site.name}}-partial");
        var engine = new TemplateEngine(System.IO.Path.Combine(directory.Path, "templates"));
        var model = new Dictionary<string, object?>
        {
            ["site"] = new Dictionary<string, object?> { ["name"] = "demo" },
            ["items"] = new[] { "one", "two" },
            ["enabled"] = true
        };

        var result = engine.Render("page", model);

        Assert.That(result, Is.EqualTo("demo:one,two,yesemptydemo-partial"));
    }

    [Test]
    public void RenderReportsUnclosedSectionsAndMissingTemplates()
    {
        using var directory = new TestDirectory();
        directory.WriteFile("templates/broken.html", "{{#items}}unfinished");
        var engine = new TemplateEngine(System.IO.Path.Combine(directory.Path, "templates"));

        Assert.Throws<InvalidDataException>(() => engine.Render("broken", new Dictionary<string, object?>()));
        Assert.Throws<FileNotFoundException>(() => engine.Render("missing", new Dictionary<string, object?>()));
    }
}
