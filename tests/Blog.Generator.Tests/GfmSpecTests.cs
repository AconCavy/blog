using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Blog.Markdown;

namespace Blog.Generator.Tests;

public sealed class GfmSpecTests
{
    private static string[][] ReadSpecExamples()
    {
        var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "TestData", "gfm-spec.txt");
        var specification = File.ReadAllText(path);
        var matches = Regex.Matches(specification,
            @"(?ms)^`{32} example(?<extension>[^\r\n]*)\n(?<markdown>.*?)^\.\n(?<html>.*?)^`{32}\n");
        if (matches.Count != 672)
            throw new InvalidDataException($"Expected 672 GFM examples, found {matches.Count}.");

        return matches.Select(match => new[]
        {
            match.Groups["extension"].Value.Trim(), match.Groups["markdown"].Value.Replace('→', '\t'),
            match.Groups["html"].Value.Replace('→', '\t')
        }).ToArray();
    }

    private static IEnumerable<TestCaseData> OfficialExamples()
    {
        var examples = ReadSpecExamples();

        for (var index = 0; index < examples.Length; index++)
        {
            var example = examples[index];
            var extensions = example[0] switch
            {
                "" => MarkdownExtensions.None,
                "table" => MarkdownExtensions.Tables,
                "strikethrough" => MarkdownExtensions.Strikethrough,
                "autolink" => MarkdownExtensions.Autolinks,
                "tagfilter" => MarkdownExtensions.None,
                "disabled" => MarkdownExtensions.TaskList,
                _ => throw new InvalidDataException($"Unknown GFM example extension: {example[0]}")
            };

            yield return new TestCaseData(example[1], example[2], extensions, example[0] == "tagfilter")
                .SetName($"GfmSpec_{index + 1:D3}");
        }
    }

    [TestCaseSource(nameof(OfficialExamples))]
    public void RenderMatchesOfficialExample(string markdown, string expectedHtml, MarkdownExtensions extensions,
        bool tagFilter)
    {
        var document =
            MarkdownParser.Parse(markdown, new MarkdownParserOptions(extensions, LegacyCmarkHtmlComments: true));
        var html = new MarkdownHtmlRenderer().Render(document,
            new MarkdownHtmlRendererOptions(TagFilter: tagFilter, CollapseNestedStrong: true));

        Assert.That(html, Is.EqualTo(expectedHtml));
    }

    private sealed record PublicExample(int Number, string Section, string Extension, string Markdown, string Html);

    private static PublicExample[] ReadPublicExamples()
    {
        var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "TestData", "gfm-public-examples.json");
        var examples = JsonSerializer.Deserialize<PublicExample[]>(File.ReadAllText(path),
                           new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                       ?? throw new InvalidDataException("Missing public GFM examples.");
        if (examples.Length != 677 || examples.Where((example, index) => example.Number != index + 1).Any())
            throw new InvalidDataException("Expected 677 consecutively numbered public GFM examples.");
        return examples;
    }

    private static IEnumerable<TestCaseData> PublicExamples()
    {
        foreach (var example in ReadPublicExamples())
        {
            var extensions = example.Extension switch
            {
                "" => MarkdownExtensions.None,
                "table" => MarkdownExtensions.Tables,
                "tasklist" => MarkdownExtensions.TaskList,
                "strikethrough" => MarkdownExtensions.Strikethrough,
                "autolink" => MarkdownExtensions.Autolinks,
                "tagfilter" => MarkdownExtensions.None,
                _ => throw new InvalidDataException($"Unknown public GFM example extension: {example.Extension}")
            };
            yield return new TestCaseData(example.Markdown, example.Html, extensions, example.Extension == "tagfilter")
                .SetName($"GfmPublic_{example.Number:D3}");
        }
    }

    [TestCaseSource(nameof(PublicExamples))]
    public void RenderMatchesPublicExample(string markdown, string expectedHtml, MarkdownExtensions extensions,
        bool tagFilter)
    {
        var document = MarkdownParser.Parse(markdown, new MarkdownParserOptions(extensions));
        var html = new MarkdownHtmlRenderer().Render(document, new MarkdownHtmlRendererOptions(TagFilter: tagFilter));

        Assert.That(html, Is.EqualTo(expectedHtml));
    }

    [Test]
    public void PublicExamplesMatchPinnedHtml()
    {
        var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "TestData", "gfm-public.html");
        var source = File.ReadAllText(path);
        var matches = Regex.Matches(source,
            "(?s)<h2 id=\"(?<section>[^\"]+)\"[^>]*>|<div class=\"example\" id=\"example-(?<number>\\d+)\">.*?<pre><code class=\"language-markdown\">(?<markdown>.*?)</code></pre>.*?<pre><code class=\"language-html\">(?<html>.*?)</code></pre>");
        var examples = ReadPublicExamples();
        var section = "";
        var index = 0;
        foreach (Match match in matches)
        {
            if (match.Groups["section"].Success)
            {
                section = match.Groups["section"].Value;
                continue;
            }

            Assert.That(index, Is.LessThan(examples.Length));
            var example = examples[index++];
            var extension = section switch
            {
                "tables-extension-" => "table",
                "task-list-items-extension-" => "tasklist",
                "strikethrough-extension-" => "strikethrough",
                "autolinks-extension-" => "autolink",
                "disallowed-raw-html-extension-" => "tagfilter",
                _ => ""
            };
            Assert.Multiple(() =>
            {
                Assert.That(match.Groups["number"].Value, Is.EqualTo(example.Number.ToString()));
                Assert.That(example.Section, Is.EqualTo(section));
                Assert.That(example.Extension, Is.EqualTo(extension));
                Assert.That(DecodeExample(match.Groups["markdown"].Value), Is.EqualTo(example.Markdown));
                Assert.That(DecodeExample(match.Groups["html"].Value), Is.EqualTo(example.Html));
            });
        }

        Assert.That(index, Is.EqualTo(examples.Length));
    }

    private static string DecodeExample(string value)
    {
        value = value.Replace("<span class=\"space\"> </span>", " ");
        Assert.That(value, Does.Not.Contain("<"), "Unexpected markup in example code");
        return WebUtility.HtmlDecode(value).Replace('→', '\t');
    }

    private static IEnumerable<TestCaseData> Examples()
    {
        yield return new TestCaseData("**strong**", "<p><strong>strong</strong></p>\n").SetName("StrongEmphasis");
        yield return new TestCaseData("~~deleted~~", "<p><del>deleted</del></p>\n").SetName("Strikethrough");
        yield return new TestCaseData("<https://example.test>",
            "<p><a href=\"https://example.test\">https://example.test</a></p>\n").SetName("Autolink");
        yield return new TestCaseData("[](https://example.test)", "<p><a href=\"https://example.test\"></a></p>\n")
            .SetName("EmptyLinkLabel");
        yield return new TestCaseData("| left | right |\n| :--- | ---: |\n| a | b |",
                "<table>\n<thead>\n<tr>\n<th align=\"left\">left</th>\n<th align=\"right\">right</th>\n</tr>\n</thead>\n<tbody>\n<tr>\n<td align=\"left\">a</td>\n<td align=\"right\">b</td>\n</tr>\n</tbody>\n</table>\n")
            .SetName("TableAlignment");
        yield return new TestCaseData("- [x] done\n- [ ] pending",
                "<ul>\n<li><input checked=\"\" disabled=\"\" type=\"checkbox\"> done</li>\n<li><input disabled=\"\" type=\"checkbox\"> pending</li>\n</ul>\n")
            .SetName("TaskList");
        yield return new TestCaseData("<script>alert(1)</script>", "&lt;script>alert(1)&lt;/script>").SetName(
            "DisallowedHtmlTagFilter");
        yield return new TestCaseData("[link](https://example.test/a%20b)",
            "<p><a href=\"https://example.test/a%20b\">link</a></p>\n").SetName("EscapedDestination");
    }

    [TestCaseSource(nameof(Examples))]
    public void RenderMatchesGfmExamples(string markdown, string expectedHtml)
    {
        var html = new MarkdownHtmlRenderer().Render(MarkdownParser.Parse(markdown));

        Assert.That(html, Is.EqualTo(expectedHtml));
    }
}