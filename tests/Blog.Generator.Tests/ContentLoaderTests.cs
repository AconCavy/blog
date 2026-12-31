using Blog.Generator;

namespace Blog.Generator.Tests;

public sealed class ContentLoaderTests
{
    [Test]
    public void LoadPostsExcludesJsonConfiguredDirectoriesAndTheirDescendants()
    {
        using var directory = new TestDirectory();
        var inputPath = Path.Combine(directory.Path, "input");
        directory.WriteFile("input/posts/drafts/_directory.json", "{\"Excluded\": true}");
        directory.WriteFile("input/posts/drafts/nested/draft.md", "Draft");
        directory.WriteFile("input/posts/visible/_directory.json", "{\"Excluded\": false}");
        directory.WriteFile("input/posts/visible/post.md", "Visible");

        var posts = ContentLoader.LoadPosts(inputPath);

        Assert.That(posts.Select(post => post.Slug), Is.EqualTo(new[] { "post" }));
    }
}