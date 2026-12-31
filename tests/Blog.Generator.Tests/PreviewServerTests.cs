using System.Net;
using System.Net.Sockets;
using Blog.Generator.Preview;

namespace Blog.Generator.Tests;

public sealed class PreviewServerTests
{
    [Test]
    public async Task RunAsyncServesStaticFilesAndHtmlRoutes()
    {
        using var directory = new TestDirectory();
        directory.WriteFile("index.html", "home");
        directory.WriteFile("posts/article/index.html", "article index");
        directory.WriteFile("posts/article.html", "article alias");
        directory.WriteFile("pages/about.html", "about alias");
        directory.WriteFile("assets/site.css", "body {}");

        var port = GetAvailablePort();
        using var cancellation = new CancellationTokenSource();
        var serverTask = new PreviewServer().RunAsync(directory.Path, port, cancellation.Token);
        using var client = new HttpClient { BaseAddress = new Uri($"http://localhost:{port}/") };

        try
        {
            using var home = await GetWhenReadyAsync(client);
            Assert.That(await home.Content.ReadAsStringAsync(), Is.EqualTo("home"));

            using var directoryIndex = await client.GetAsync("posts/article/");
            Assert.That(await directoryIndex.Content.ReadAsStringAsync(), Is.EqualTo("article index"));

            using var extensionlessRoute = await client.GetAsync("posts/article");
            Assert.That(await extensionlessRoute.Content.ReadAsStringAsync(), Is.EqualTo("article index"));

            using var htmlAlias = await client.GetAsync("pages/about");
            Assert.That(await htmlAlias.Content.ReadAsStringAsync(), Is.EqualTo("about alias"));

            using var css = await client.GetAsync("assets/site.css");
            Assert.That(css.Content.Headers.ContentType?.ToString(), Is.EqualTo("text/css; charset=utf-8"));
            Assert.That(await css.Content.ReadAsStringAsync(), Is.EqualTo("body {}"));

            using var missing = await client.GetAsync("missing");
            Assert.That(missing.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(await missing.Content.ReadAsStringAsync(), Is.EqualTo("Not Found"));
        }
        finally
        {
            cancellation.Cancel();
            try
            {
                await serverTask.WaitAsync(TimeSpan.FromSeconds(5));
            }
            catch (OperationCanceledException)
            {
            }
        }
    }

    [Test]
    public async Task RunWithHotReloadAsyncInvokesRegenerationCallback()
    {
        using var directory = new TestDirectory();
        directory.WriteFile("index.html", "home");

        var port = GetAvailablePort();
        using var cancellation = new CancellationTokenSource();
        var updatedTypesSource = new TaskCompletionSource<Type[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var serverTask = new PreviewServer().RunWithHotReloadAsync(directory.Path, port,
            (updatedTypes, _) =>
            {
                updatedTypesSource.TrySetResult(updatedTypes);
                return Task.CompletedTask;
            }, cancellation.Token);
        using var client = new HttpClient { BaseAddress = new Uri($"http://localhost:{port}/") };

        try
        {
            using var home = await GetWhenReadyAsync(client);
            Assert.That(await home.Content.ReadAsStringAsync(), Is.EqualTo("home"));

            HotReloadHandler.UpdateApplication([typeof(PreviewServerTests)]);
            var updatedTypes = await updatedTypesSource.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.That(updatedTypes, Is.EqualTo(new[] { typeof(PreviewServerTests) }));
        }
        finally
        {
            cancellation.Cancel();
            try
            {
                await serverTask.WaitAsync(TimeSpan.FromSeconds(5));
            }
            catch (OperationCanceledException)
            {
            }
        }
    }

    private static async Task<HttpResponseMessage> GetWhenReadyAsync(HttpClient client)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                return await client.GetAsync("/");
            }
            catch (HttpRequestException)
            {
                await Task.Delay(50);
            }
        }

        throw new TimeoutException("The preview server did not start in time.");
    }

    private static int GetAvailablePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}