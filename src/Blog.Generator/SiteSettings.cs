using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace Blog.Generator;

public sealed record SiteSettings
{
    private SiteSettings(string settingsFile, IReadOnlyDictionary<string, object?> values)
    {
        SettingsFile = settingsFile;
        Values = values;
        var settingsDirectory = Path.GetDirectoryName(settingsFile)!;
        ThemeDirectory = ResolvePath(settingsDirectory, GetString(values, "ThemePath", "theme"));
        InputPath = ResolvePath(settingsDirectory, GetString(values, "InputPath", "../../input"));
        OutputPath = ResolvePath(settingsDirectory, GetString(values, "OutputPath", "output"));
        ThemeInputPath = Path.Combine(ThemeDirectory, "input");
        Host = GetString(values, "Host", "blog.aconcavy.dev");
        LinksUseHttps = GetBoolean(values, "LinksUseHttps", true);
        BaseUrl = BuildBaseUrl(Host, LinksUseHttps);
        SiteTitle = GetString(values, "SiteTitle", "acon.log");
        Description = GetString(values, "Description", SiteTitle);
        Copyright = GetString(values, "Copyright", SiteTitle);
        IndexPageSize = GetInt(values, "IndexPageSize", 3);
        TagPageSize = GetInt(values, "TagPageSize", 10);
        FeedSize = GetInt(values, "FeedSize", 10);
        FeedRss = GetBoolean(values, "FeedRss", true);
        FeedAtom = GetBoolean(values, "FeedAtom", true);
        DateTimeDisplayCulture = GetString(values, "DateTimeDisplayCulture", "ja-JP");
        DateFormat = GetString(values, "DateFormat", "D");
        PreviewPort = GetInt(values, "PreviewPort", 5080);
    }

    public string SettingsFile { get; }
    public IReadOnlyDictionary<string, object?> Values { get; }
    public string InputPath { get; }
    public string OutputPath { get; }
    public string ThemeDirectory { get; }
    public string ThemeInputPath { get; }
    public string Host { get; }
    public bool LinksUseHttps { get; }
    public string BaseUrl { get; }
    public string SiteTitle { get; }
    public string Description { get; }
    public string Copyright { get; }
    public int IndexPageSize { get; }
    public int TagPageSize { get; }
    public int FeedSize { get; }
    public bool FeedRss { get; }
    public bool FeedAtom { get; }
    public string DateTimeDisplayCulture { get; }
    public string DateFormat { get; }
    public int PreviewPort { get; }

    public static SiteSettings Load(string settingsPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(settingsPath);
        var fullSettingsPath = Path.GetFullPath(settingsPath);
        if (!File.Exists(fullSettingsPath))
            throw new FileNotFoundException($"Settings file was not found: {fullSettingsPath}", fullSettingsPath);

        var settingsDirectory = Path.GetDirectoryName(fullSettingsPath)!;
        var siteConfiguration = new ConfigurationBuilder()
            .AddJsonFile(fullSettingsPath, optional: false, reloadOnChange: false)
            .AddEnvironmentVariables("Blog_")
            .Build();
        using var siteConfigurationLifetime = siteConfiguration as IDisposable;
        var siteSection = GetSiteSection(siteConfiguration);
        var themePath = ResolvePath(settingsDirectory, GetString(ReadValues(siteSection), "ThemePath", "theme"));
        var themeSettingsPath = Path.Combine(themePath, "themesettings.json");

        var configurationBuilder = new ConfigurationBuilder();
        if (File.Exists(themeSettingsPath))
            configurationBuilder.AddJsonFile(themeSettingsPath, optional: true, reloadOnChange: false);
        var configuration = configurationBuilder
            .AddJsonFile(fullSettingsPath, optional: false, reloadOnChange: false)
            .AddEnvironmentVariables("Blog_")
            .Build();
        using var configurationLifetime = configuration as IDisposable;
        return Load(configuration, fullSettingsPath);
    }

    public static SiteSettings Load(IConfiguration configuration, string settingsPath)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(settingsPath);
        return new SiteSettings(Path.GetFullPath(settingsPath), ReadValues(GetSiteSection(configuration)));
    }

    public SiteSettings WithOverrides(string? outputPath = null, int? previewPort = null)
    {
        if (outputPath is null && previewPort is null) return this;
        var values = Values.ToDictionary(item => item.Key, item => item.Value, StringComparer.OrdinalIgnoreCase);
        if (outputPath is not null) values["OutputPath"] = ResolvePath(Environment.CurrentDirectory, outputPath);
        if (previewPort is not null) values["PreviewPort"] = previewPort.Value.ToString(CultureInfo.InvariantCulture);
        return new SiteSettings(SettingsFile, values);
    }

    public IReadOnlyDictionary<string, object?> ToTemplateValues()
    {
        var values = Values.ToDictionary(item => item.Key, item => item.Value, StringComparer.OrdinalIgnoreCase);
        values["InputPath"] = InputPath;
        values["OutputPath"] = OutputPath;
        values["ThemePath"] = ThemeDirectory;
        values["ThemeInputPath"] = ThemeInputPath;
        values["Host"] = Host;
        values["LinksUseHttps"] = LinksUseHttps;
        values["BaseUrl"] = BaseUrl;
        values["SiteTitle"] = SiteTitle;
        values["Description"] = Description;
        values["Copyright"] = Copyright;
        values["IndexPageSize"] = IndexPageSize;
        values["TagPageSize"] = TagPageSize;
        values["FeedSize"] = FeedSize;
        values["FeedRss"] = FeedRss;
        values["FeedAtom"] = FeedAtom;
        values["DateTimeDisplayCulture"] = DateTimeDisplayCulture;
        values["DateFormat"] = DateFormat;
        values["PreviewPort"] = PreviewPort;
        return values;
    }

    private static string ResolvePath(string baseDirectory, string path) => Path.GetFullPath(path, baseDirectory);

    private static IConfiguration GetSiteSection(IConfiguration configuration)
    {
        var siteSection = configuration.GetSection("Site");
        return siteSection.Exists() ? siteSection : configuration;
    }

    private static IReadOnlyDictionary<string, object?> ReadValues(IConfiguration configuration) =>
        configuration.GetChildren().ToDictionary(section => section.Key, ReadValue,
            StringComparer.OrdinalIgnoreCase);

    private static object? ReadValue(IConfigurationSection section)
    {
        var children = section.GetChildren().ToArray();
        if (children.Length == 0) return section.Value;

        if (children.All(child => int.TryParse(child.Key, NumberStyles.None, CultureInfo.InvariantCulture, out _)))
            return children.OrderBy(child => int.Parse(child.Key, CultureInfo.InvariantCulture))
                .Select(ReadValue).ToArray();

        return children.ToDictionary(child => child.Key, ReadValue, StringComparer.OrdinalIgnoreCase);
    }

    private static string BuildBaseUrl(string host, bool useHttps)
    {
        var scheme = useHttps ? Uri.UriSchemeHttps : Uri.UriSchemeHttp;
        var authority = host.Trim().TrimEnd('/');
        if (Uri.TryCreate(authority, UriKind.Absolute, out var existing))
            return new UriBuilder(existing) { Scheme = scheme, Port = existing.IsDefaultPort ? -1 : existing.Port }.Uri
                .ToString().TrimEnd('/');
        return $"{scheme}://{authority}";
    }

    private static string GetString(IReadOnlyDictionary<string, object?> values, string name, string fallback) =>
        values.TryGetValue(name, out var value) && value is not null
            ? Convert.ToString(value, CultureInfo.InvariantCulture) ?? fallback
            : fallback;

    private static bool GetBoolean(IReadOnlyDictionary<string, object?> values, string name, bool fallback) =>
        values.TryGetValue(name, out var value) &&
        bool.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out var parsed)
            ? parsed
            : fallback;

    private static int GetInt(IReadOnlyDictionary<string, object?> values, string name, int fallback) =>
        values.TryGetValue(name, out var value) && int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture),
            NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed > 0
            ? parsed
            : fallback;
}