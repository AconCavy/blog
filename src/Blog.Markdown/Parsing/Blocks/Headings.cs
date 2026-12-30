using System.Text.RegularExpressions;

namespace Blog.Markdown.Parsing.Blocks;

internal sealed partial class BlockParser
{
    [GeneratedRegex(@"^ {0,3}(#{1,6})(?:[ \t]+(.*)|[ \t]*)$", RegexOptions.Compiled)]
    private static partial Regex AtxHeading { get; }

    private static bool TryHeading(string text, out MarkdownElement heading)
    {
        var match = AtxHeading.Match(text);
        if (!match.Success)
        {
            heading = null!;
            return false;
        }

        var content = match.Groups[2].Value.TrimEnd(' ', '\t');
        content = Regex.Replace(content, @"(?:^|[ \t]+)#+[ \t]*$", "");
        heading = new MarkdownElement(MarkdownElementType.Heading, [], content,
            Level: match.Groups[1].Length);
        return true;
    }
}