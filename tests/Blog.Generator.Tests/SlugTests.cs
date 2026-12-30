using Blog.Generator;

namespace Blog.Generator.Tests;

public sealed class SlugTests
{
    [TestCase("Hello, World!", "hello-world")]
    [TestCase("  MULTI---word  ", "multi-word")]
    [TestCase("日本語", "")]
    public void CreateUsesAsciiLowercaseSlugs(string input, string expected)
    {
        Assert.That(Slug.Create(input), Is.EqualTo(expected));
    }
}
