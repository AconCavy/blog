using Blog.Generator;
using Blog.Generator.Yaml;

namespace Blog.Generator.Tests;

public sealed class SimpleYamlTests
{
    [Test]
    public void ParseSupportsScalarsQuotesCommentsAndLists()
    {
        var values =
            SimpleYaml.Parse(
                "Title: 'A: title' # comment\nDescription: \"A \\\"quoted\\\" value\"\nTags: [one, 'two, too', \"three\"]");

        Assert.That(values["Title"], Is.EqualTo("A: title"));
        Assert.That(values["Description"], Is.EqualTo("A \"quoted\" value"));
        Assert.That(values["Tags"], Is.EqualTo(new[] { "one", "two, too", "three" }));
    }

    [Test]
    public void ParseSupportsBlockLists()
    {
        var values = SimpleYaml.Parse("Tags:\n  - first\n  - second");

        Assert.That(values["Tags"], Is.EqualTo(new[] { "first", "second" }));
    }
}