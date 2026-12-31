using System.Security.Cryptography;
using System.Text.Json;
using Blog.Markdown;

namespace Blog.Markdown.Tests;

public sealed class NamedCharacterReferenceTests
{
    [Test]
    public void DecodesPreviouslyUnsupportedNamesInTextAndLinks()
    {
        var document = MarkdownParser.Parse("&Acy; &Afr; &AMP; &NotEqualTilde; [x](/&Acy; \"&Afr;\")");
        var paragraph = document.Blocks.Single();
        Assert.That(document.GetText(paragraph.Children[0]), Is.EqualTo("\u0410 \U0001D504 & \u2242\u0338 "));
        var link = (LinkElement)paragraph.Children[1];
        Assert.That(link.Url, Is.EqualTo("/\u0410"));
        Assert.That(link.Title, Is.EqualTo("\U0001D504"));
    }

    [Test]
    public void DecodesNamesInReferenceDefinitions()
    {
        var paragraph = MarkdownParser.Parse("[x][ref]\n\n[ref]: /&Acy; \"&NotEqualTilde;\"").Blocks.Single();
        var link = (LinkElement)paragraph.Children.Single();
        Assert.That(link.Url, Is.EqualTo("/\u0410"));
        Assert.That(link.Title, Is.EqualTo("\u2242\u0338"));
    }

    [Test]
    public void ReferenceDefinitionsUseTheSameEntityTableAsInlineLinks()
    {
        var paragraph = MarkdownParser.Parse("[x][ref]\n\n[ref]: /&Dcaron; \"&ngE;\"").Blocks.Single();
        var link = (LinkElement)paragraph.Children.Single();
        Assert.That(link.Url, Is.EqualTo("/\u010E"));
        Assert.That(link.Title, Is.EqualTo("\u2267\u0338"));
    }

    [Test]
    public void PreservesInvalidEscapedAndCodeSpanReferences()
    {
        var document = MarkdownParser.Parse("&notAnEntity; &AMP &Amp; \\&Acy; `&Acy;` &#0; &#xD800; &#1114112; &#x41;");
        var paragraph = document.Blocks.Single();
        Assert.That(document.GetText(paragraph.Children[0]), Is.EqualTo("&notAnEntity; &AMP &Amp; &Acy; "));
        Assert.That(paragraph.Children[1].Type, Is.EqualTo(MarkdownElementType.CodeSpan));
        Assert.That(document.GetText(paragraph.Children[1]), Is.EqualTo("&Acy;"));
        Assert.That(document.GetText(paragraph.Children[2]), Is.EqualTo(" \uFFFD \uFFFD \uFFFD A"));
    }

    [Test]
    public void UsesHtml5ValuesAndDecodesOnlyOnce()
    {
        var document = MarkdownParser.Parse("&lang; &rang; &apos; &QUOT; &amp;amp;");
        var paragraph = document.Blocks.Single();
        Assert.That(document.GetText(paragraph.Children.Single()), Is.EqualTo("\u27E8 \u27E9 ' \" &amp;"));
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
            var document = MarkdownParser.Parse(entry.Name);
            var actual = document.Blocks.Single().Children.Single();
            Assert.That(document.GetText(actual), Is.EqualTo(expected), entry.Name);
        }
    }
}