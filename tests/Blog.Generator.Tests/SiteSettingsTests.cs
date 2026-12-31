using Blog.Generator;
using Microsoft.Extensions.Configuration;

namespace Blog.Generator.Tests;

public sealed class SiteSettingsTests
{
    [Test]
    public void LoadMergesThemeDefaultsAndSiteOverridesWithSettingsRelativePaths()
    {
        using var directory = new TestDirectory();
        directory.WriteFile("theme/themesettings.json",
            """{"Site":{"IndexPageSize":9,"TagPageSize":7,"ThemeValue":"from-theme"}}""");
        var settingsPath = directory.WriteFile("settings.json",
            """{"Site":{"ThemePath":"theme","InputPath":"content","OutputPath":"generated","SiteTitle":"My Site","IndexPageSize":2}}""");

        var settings = SiteSettings.Load(settingsPath);

        Assert.That(settings.IndexPageSize, Is.EqualTo(2));
        Assert.That(settings.TagPageSize, Is.EqualTo(7));
        Assert.That(settings.Values["ThemeValue"], Is.EqualTo("from-theme"));
        Assert.That(settings.InputPath, Is.EqualTo(System.IO.Path.Combine(directory.Path, "content")));
        Assert.That(settings.OutputPath, Is.EqualTo(System.IO.Path.Combine(directory.Path, "generated")));
        Assert.That(settings.SiteTitle, Is.EqualTo("My Site"));
    }

    [Test]
    public void WithOverridesReplacesOutputAndPreviewPort()
    {
        using var directory = new TestDirectory();
        var settingsPath =
            directory.WriteFile("settings.json", """{"Site":{"OutputPath":"output","PreviewPort":5080}}""");
        var settings = SiteSettings.Load(settingsPath).WithOverrides("override-output", 5090);

        Assert.That(settings.OutputPath, Is.EqualTo(System.IO.Path.GetFullPath("override-output")));
        Assert.That(settings.PreviewPort, Is.EqualTo(5090));
    }

    [Test]
    public void LoadReadsStandardConfigurationAndNestedValues()
    {
        using var directory = new TestDirectory();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Site:Host"] = "example.test",
                ["Site:LinksUseHttps"] = "false",
                ["Site:IndexPageSize"] = "4",
                ["Site:Labels:0"] = "first",
                ["Site:Labels:1"] = "second"
            })
            .Build();

        var settings = SiteSettings.Load(configuration, System.IO.Path.Combine(directory.Path, "settings.json"));

        Assert.That(settings.BaseUrl, Is.EqualTo("http://example.test"));
        Assert.That(settings.IndexPageSize, Is.EqualTo(4));
        Assert.That(settings.Values["Labels"], Is.EqualTo(new[] { "first", "second" }));
    }
}