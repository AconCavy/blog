using Blog.Generator;

namespace Blog.Generator.Tests;

public sealed class SiteSettingsTests
{
    [Test]
    public void LoadMergesThemeDefaultsAndSiteOverridesWithSettingsRelativePaths()
    {
        using var directory = new TestDirectory();
        directory.WriteFile("theme/themesettings.yml", "IndexPageSize: 9\nTagPageSize: 7\nThemeValue: from-theme");
        var settingsPath = directory.WriteFile("settings.yml", "ThemePath: theme\nInputPath: content\nOutputPath: generated\nSiteTitle: \"My Site\"\nIndexPageSize: 2");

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
        var settingsPath = directory.WriteFile("settings.yml", "OutputPath: output\nPreviewPort: 5080");
        var settings = SiteSettings.Load(settingsPath).WithOverrides("override-output", 5090);

        Assert.That(settings.OutputPath, Is.EqualTo(System.IO.Path.GetFullPath("override-output")));
        Assert.That(settings.PreviewPort, Is.EqualTo(5090));
    }
}
