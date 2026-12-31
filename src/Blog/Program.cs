using Blog.Generator.Commands;

namespace Blog;

public static class Program
{
    public static Task<int> Main(string[] args) =>
        new GeneratorCommand(typeof(Program).Assembly,
                Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "settings.json")))
            .RunAsync(args);
}