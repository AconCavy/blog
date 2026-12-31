using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Blog.Generator.Preview;

public sealed class PreviewServer
{
    public Task RunAsync(string directory, int port = 5080, CancellationToken cancellationToken = default) =>
        RunCoreAsync(directory, port, null, cancellationToken);

    public Task RunWithHotReloadAsync(string directory, int port,
        Func<Type[], CancellationToken, Task> regenerateAsync, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(regenerateAsync);
        return RunCoreAsync(directory, port, regenerateAsync, cancellationToken);
    }

    private async Task RunCoreAsync(string directory, int port,
        Func<Type[], CancellationToken, Task>? regenerateAsync, CancellationToken cancellationToken)
    {
        var root = Path.GetFullPath(directory);
        if (!Directory.Exists(root))
            throw new DirectoryNotFoundException($"The generated site directory was not found: {root}");

        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { Args = [], ContentRootPath = root });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls($"http://localhost:{port}/");

        using var fileProvider = new PhysicalFileProvider(root);
        using var app = builder.Build();
        app.Use(async (HttpContext context, RequestDelegate next) =>
        {
            var candidate = ResolveCandidatePath(root, context.Request.Path.Value ?? "/");
            if (candidate is null)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            var requestPath = context.Request.Path.Value ?? "/";
            if (Directory.Exists(candidate))
                context.Request.Path = new PathString(requestPath.TrimEnd('/') + "/index.html");
            else if (!File.Exists(candidate) && File.Exists(candidate + ".html"))
                context.Request.Path = new PathString(requestPath + ".html");

            await next(context);
        });
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = fileProvider,
            ContentTypeProvider = CreateContentTypeProvider(),
            ServeUnknownFileTypes = true,
            DefaultContentType = "application/octet-stream"
        });
        app.Run(async context =>
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            context.Response.ContentType = "text/plain; charset=utf-8";
            await context.Response.WriteAsync("Not Found", context.RequestAborted);
        });

        await app.StartAsync(cancellationToken);
        Console.WriteLine($"Preview server is running at http://localhost:{port}/");
        Console.WriteLine("Press Ctrl+C to stop.");
        var regenerationTask = regenerateAsync is null
            ? Task.CompletedTask
            : RegenerateOnHotReloadAsync(regenerateAsync, cancellationToken);
        try
        {
            await app.WaitForShutdownAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
            await regenerationTask;
        }
    }

    private static async Task RegenerateOnHotReloadAsync(Func<Type[], CancellationToken, Task> regenerateAsync,
        CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var updatedTypes in HotReloadHandler.ReadUpdatesAsync(cancellationToken))
            {
                try
                {
                    await regenerateAsync(updatedTypes, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    Console.Error.WriteLine($"Site regeneration after Hot Reload failed: {exception.Message}");
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private static string? ResolveCandidatePath(string root, string requestPath)
    {
        var relativePath = requestPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var candidate = Path.GetFullPath(Path.Combine(root, relativePath));
        var rootPrefix = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;
        return candidate.Equals(root, StringComparison.OrdinalIgnoreCase) ||
               candidate.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)
            ? candidate
            : null;
    }

    private static FileExtensionContentTypeProvider CreateContentTypeProvider()
    {
        var provider = new FileExtensionContentTypeProvider();
        provider.Mappings[".html"] = "text/html; charset=utf-8";
        provider.Mappings[".css"] = "text/css; charset=utf-8";
        provider.Mappings[".js"] = "text/javascript; charset=utf-8";
        provider.Mappings[".xml"] = "application/xml; charset=utf-8";
        provider.Mappings[".rss"] = "application/rss+xml; charset=utf-8";
        provider.Mappings[".atom"] = "application/atom+xml; charset=utf-8";
        return provider;
    }
}