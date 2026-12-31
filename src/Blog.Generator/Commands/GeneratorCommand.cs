using System.Reflection;
using Blog.Generator.Preview;

namespace Blog.Generator.Commands;

public sealed class GeneratorCommand
{
    private readonly Assembly _templateAssembly;
    private readonly string _defaultSettingsPath;
    private readonly TextWriter _output;
    private readonly TextWriter _error;

    public GeneratorCommand(Assembly templateAssembly, string defaultSettingsPath, TextWriter? output = null,
        TextWriter? error = null)
    {
        ArgumentNullException.ThrowIfNull(templateAssembly);
        ArgumentException.ThrowIfNullOrWhiteSpace(defaultSettingsPath);
        _templateAssembly = templateAssembly;
        _defaultSettingsPath = Path.GetFullPath(defaultSettingsPath);
        _output = output ?? Console.Out;
        _error = error ?? Console.Error;
    }

    public async Task<int> RunAsync(IReadOnlyList<string> args, CancellationToken cancellationToken = default)
    {
        try
        {
            var rootDirectory = FindProjectRoot(_defaultSettingsPath);
            var commandIndex = args.Count > 0 && args[0] == "--" ? 1 : 0;
            var command = commandIndex < args.Count ? args[commandIndex].ToLowerInvariant() : "build";
            var options = ParseOptions(args.Skip(commandIndex + 1).ToArray(), rootDirectory, _defaultSettingsPath);

            if (command is not ("build" or "preview"))
            {
                _error.WriteLine(
                    "Usage: <app> [build|preview] [--settings <file>] [--output <directory>] [--port <port>]");
                return 1;
            }

            var settings = SiteSettings.Load(options.SettingsPath).WithOverrides(options.OutputPath, options.Port);
            var generator = new SiteGenerator(_templateAssembly);
            await generator.GenerateAsync(settings, cancellationToken);
            _output.WriteLine($"Generated site at {settings.OutputPath}");
            if (command != "preview") return 0;

            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            ConsoleCancelEventHandler cancelHandler = (_, eventArgs) =>
            {
                eventArgs.Cancel = true;
                cancellation.Cancel();
            };
            Console.CancelKeyPress += cancelHandler;
            try
            {
                await new PreviewServer().RunWithHotReloadAsync(settings.OutputPath, settings.PreviewPort,
                    async (updatedTypes, token) =>
                    {
                        await generator.GenerateAsync(settings, updatedTypes, token);
                        _output.WriteLine($"Regenerated site after Hot Reload at {settings.OutputPath}");
                    }, cancellation.Token);
            }
            finally
            {
                Console.CancelKeyPress -= cancelHandler;
            }

            return 0;
        }
        catch (Exception exception)
        {
            _error.WriteLine(exception.Message);
            return 1;
        }
    }

    private static CommandOptions ParseOptions(IReadOnlyList<string> args, string rootDirectory,
        string defaultSettingsPath)
    {
        var settingsPath = defaultSettingsPath;
        string? outputDirectory = null;
        int? port = null;
        for (var index = 0; index < args.Count; index++)
        {
            switch (args[index])
            {
                case "--settings":
                    if (index + 1 >= args.Count)
                        throw new ArgumentException("The --settings option requires a file.");
                    settingsPath = Path.GetFullPath(args[++index], rootDirectory);
                    break;
                case "--output":
                    if (index + 1 >= args.Count)
                        throw new ArgumentException("The --output option requires a directory.");
                    outputDirectory = Path.GetFullPath(args[++index], rootDirectory);
                    break;
                case "--port":
                    if (index + 1 >= args.Count || !int.TryParse(args[++index], out var parsedPort) ||
                        parsedPort is <= 0 or > 65535)
                        throw new ArgumentException("The --port option requires a port between 1 and 65535.");
                    port = parsedPort;
                    break;
                default:
                    throw new ArgumentException($"Unknown option: {args[index]}");
            }
        }

        return new CommandOptions(settingsPath, outputDirectory, port);
    }

    private static string FindProjectRoot(string defaultSettingsPath)
    {
        foreach (var startDirectory in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
        {
            var current = new DirectoryInfo(startDirectory);
            while (current is not null)
            {
                if (current.EnumerateFiles("*.sln").Any()) return current.FullName;
                current = current.Parent;
            }
        }

        return Path.GetDirectoryName(defaultSettingsPath) ?? Environment.CurrentDirectory;
    }

    private sealed record CommandOptions(string SettingsPath, string? OutputPath, int? Port);
}