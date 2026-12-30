using System.Text.RegularExpressions;
using Blog.Generator;

namespace Blog;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        try
        {
            var rootDirectory = FindProjectRoot();
            var commandIndex = args.Length > 0 && args[0] == "--" ? 1 : 0;
            var command = commandIndex < args.Length ? args[commandIndex].ToLowerInvariant() : "build";
            var options = ParseOptions(args.Skip(commandIndex + 1).ToArray(), rootDirectory);

            if (command is not ("build" or "preview"))
            {
                Console.Error.WriteLine("Usage: Blog [build|preview] [--settings <file>] [--output <directory>] [--port <port>]");
                return 1;
            }

            var settings = SiteSettings.Load(options.SettingsPath).WithOverrides(options.OutputPath, options.Port);
            await new SiteGenerator().GenerateAsync(settings, new MarkdownContentConverter());
            Console.WriteLine($"Generated site at {settings.OutputPath}");
            if (command != "preview") return 0;

            using var cancellation = new CancellationTokenSource();
            Console.CancelKeyPress += (_, eventArgs) =>
            {
                eventArgs.Cancel = true;
                cancellation.Cancel();
            };
            try
            {
                await new PreviewServer().RunAsync(settings.OutputPath, settings.PreviewPort, cancellation.Token);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                return 0;
            }
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }

    private static CommandOptions ParseOptions(IReadOnlyList<string> args, string rootDirectory)
    {
        var settingsPath = Path.Combine(rootDirectory, "src", "Blog", "settings.yml");
        string? outputDirectory = null;
        int? port = null;
        for (var index = 0; index < args.Count; index++)
        {
            switch (args[index])
            {
                case "--settings":
                    if (index + 1 >= args.Count) throw new ArgumentException("The --settings option requires a file.");
                    settingsPath = Path.GetFullPath(args[++index], rootDirectory);
                    break;
                case "--output":
                    if (index + 1 >= args.Count) throw new ArgumentException("The --output option requires a directory.");
                    outputDirectory = Path.GetFullPath(args[++index], rootDirectory);
                    break;
                case "--port":
                    if (index + 1 >= args.Count || !int.TryParse(args[++index], out var parsedPort) || parsedPort is <= 0 or > 65535)
                        throw new ArgumentException("The --port option requires a port between 1 and 65535.");
                    port = parsedPort;
                    break;
                default:
                    throw new ArgumentException($"Unknown option: {args[index]}");
            }
        }

        return new CommandOptions(settingsPath, outputDirectory, port);
    }

    private static string FindProjectRoot()
    {
        foreach (var startDirectory in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
        {
            var current = new DirectoryInfo(startDirectory);
            while (current is not null)
            {
                if (File.Exists(Path.Combine(current.FullName, "Blog.sln"))) return current.FullName;
                current = current.Parent;
            }
        }
        throw new DirectoryNotFoundException("Could not find Blog.sln from the current directory.");
    }

    private sealed record CommandOptions(string SettingsPath, string? OutputPath, int? Port);
}

internal sealed class MarkdownContentConverter : IContentConverter
{
    private static readonly Regex RelativeAssetsPattern = new(@"\]\((?:\./)?assets/", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public string Convert(string markdown)
    {
        var normalized = RelativeAssetsPattern.Replace(markdown, "](/assets/");
        return global::Blog.Markdown.Markdown.ToHtml(normalized);
    }
}