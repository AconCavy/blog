using Blog.Generator;
using Blog.Generator.Yaml;

namespace Blog.Generator.Tests;

public sealed class FrontMatterParserTests
{
    [Test]
    public void ParseSeparatesMetadataFromContentAndParsesDatesAndLists()
    {
        var document =
            FrontMatterParser.Parse("---\nTitle: Example\nPublished: 04/20/2024\nTags: [one, two]\n---\nBody text");

        Assert.That(document.Values["Title"], Is.EqualTo("Example"));
        Assert.That(document.Content, Is.EqualTo("Body text"));
        Assert.That(FrontMatterParser.ParseDate(document.Values["Published"])!.Value.Year, Is.EqualTo(2024));
        Assert.That(FrontMatterParser.ParseList(document.Values["Tags"]), Is.EqualTo(new[] { "one", "two" }));
    }

    [Test]
    public void ParseReturnsEntireSourceWhenFrontMatterIsMissingOrUnclosed()
    {
        const string source = "# Body";
        var missing = FrontMatterParser.Parse(source);
        var unclosed = FrontMatterParser.Parse("---\nTitle: incomplete");

        Assert.That(missing.Values, Is.Empty);
        Assert.That(missing.Content, Is.EqualTo(source));
        Assert.That(unclosed.Values, Is.Empty);
        Assert.That(unclosed.Content, Is.EqualTo("---\nTitle: incomplete"));
    }
}