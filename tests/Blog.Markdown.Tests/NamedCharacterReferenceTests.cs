using System.Security.Cryptography;
using System.Text.Json;
using Blog.Markdown;

namespace Blog.Markdown.Tests;

public sealed class NamedCharacterReferenceTests
{
    [Test]
    public void DecodesPreviouslyUnsupportedNamesInTextAndLinks()
    {
        var paragraph = MarkdownParser.Parse("&Acy; &Afr; &AMP; &NotEqualTilde; [x](/&Acy; \"&Afr;\")").Blocks.Single();
        Assert.That(paragraph.Children[0].Text, Is.EqualTo("\u0410 \U0001D504 & \u2242\u0338 "));
        Assert.That(paragraph.Children[1].Url, Is.EqualTo("/\u0410"));
        Assert.That(paragraph.Children[1].Title, Is.EqualTo("\U0001D504"));
    }

    [Test]
    public void DecodesNamesInReferenceDefinitions()
    {
        var paragraph = MarkdownParser.Parse("[x][ref]\n\n[ref]: /&Acy; \"&NotEqualTilde;\"").Blocks.Single();
        var link = paragraph.Children.Single();
        Assert.That(link.Url, Is.EqualTo("/\u0410"));
        Assert.That(link.Title, Is.EqualTo("\u2242\u0338"));
    }

    [Test]
    public void ReferenceDefinitionsUseTheSameEntityTableAsInlineLinks()
    {
        var paragraph = MarkdownParser.Parse("[x][ref]\n\n[ref]: /&Dcaron; \"&ngE;\"").Blocks.Single();
        var link = paragraph.Children.Single();
        Assert.That(link.Url, Is.EqualTo("/\u010E"));
        Assert.That(link.Title, Is.EqualTo("\u2267\u0338"));
    }

    [Test]
    public void PreservesInvalidEscapedAndCodeSpanReferences()
    {
        var paragraph = MarkdownParser.Parse("&notAnEntity; &AMP &Amp; \\&Acy; `&Acy;` &#0; &#xD800; &#1114112; &#x41;")
            .Blocks.Single();
        Assert.That(paragraph.Children[0].Text, Is.EqualTo("&notAnEntity; &AMP &Amp; &Acy; "));
        Assert.That(paragraph.Children[1].Type, Is.EqualTo(MarkdownElementType.CodeSpan));
        Assert.That(paragraph.Children[1].Text, Is.EqualTo("&Acy;"));
        Assert.That(paragraph.Children[2].Text, Is.EqualTo(" \uFFFD \uFFFD \uFFFD A"));
    }

    [Test]
    public void UsesHtml5ValuesAndDecodesOnlyOnce()
    {
        var paragraph = MarkdownParser.Parse("&lang; &rang; &apos; &QUOT; &amp;amp;").Blocks.Single();
        Assert.That(paragraph.Children.Single().Text, Is.EqualTo("\u27E8 \u27E9 ' \" &amp;"));
    }

    [Test]
    public void EmbeddedWhatwgDataMatchesPinnedSnapshot()
    {
        using var stream = typeof(MarkdownParser).Assembly.GetManifestResourceStream("Blog.Markdown.entities.json");
        Assert.That(stream, Is.Not.Null);
        Assert.That(Convert.ToHexString(SHA256.HashData(stream!)),
            Is.EqualTo("D741D877AC77C4194C4AD526B5B4A19AEF8DFE411AB840A466891CDBB9F362E6"));
    }

    [Test]
    public void DecodesEverySemicolonTerminatedWhatwgEntity()
    {
        using var stream = typeof(MarkdownParser).Assembly.GetManifestResourceStream("Blog.Markdown.entities.json");
        Assert.That(stream, Is.Not.Null);
        using var data = JsonDocument.Parse(stream!);
        var entries = data.RootElement.EnumerateObject().Where(entry => entry.Name.EndsWith(';')).ToArray();
        Assert.That(entries, Has.Length.EqualTo(2125));

        foreach (var entry in entries)
        {
            var expected = entry.Value.GetProperty("characters").GetString();
            var actual = MarkdownParser.Parse(entry.Name).Blocks.Single().Children.Single();
            Assert.That(actual.Text, Is.EqualTo(expected), entry.Name);
        }
    }
}