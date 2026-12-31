using System.Threading.Channels;

namespace Blog.Generator.Preview;

public static class HotReloadHandler
{
    private static readonly Channel<Type[]> Updates = Channel.CreateUnbounded<Type[]>(new UnboundedChannelOptions
    {
        SingleReader = true,
        SingleWriter = false
    });

    public static void UpdateApplication(Type[]? updatedTypes) => Updates.Writer.TryWrite(updatedTypes ?? []);

    internal static IAsyncEnumerable<Type[]> ReadUpdatesAsync(CancellationToken cancellationToken) =>
        Updates.Reader.ReadAllAsync(cancellationToken);
}