using Kododo.CultureWay.Core.Model;
using Kododo.CultureWay.Localization;
using Kododo.CultureWay.Store;
using Kododo.CultureWay.UI;
using Xunit;

namespace Kododo.CultureWay.Tests.Unit;

public class EditorWriterTests
{
    [Fact]
    public async Task Write_ReloadsTheCacheFromTheStore()
    {
        var cache = new TranslationCache();
        var writer = new EditorWriter(new InMemoryStore(), cache, new EditorWriteLock());

        var result = await writer.WriteAsync(async (store, ct) =>
        {
            await store.SetAsync([new Translation("Title", "en", "Shop")], ct);
            return 42;
        });

        Assert.Equal(42, result);
        Assert.True(cache.TryGetValue("Title", "en", out var value));
        Assert.Equal("Shop", value);
    }

    [Fact]
    public async Task Write_WaitsForTheEditorsWrites()
    {
        var writeLock = new EditorWriteLock();
        var writer = new EditorWriter(new InMemoryStore(), new TranslationCache(), writeLock);
        var held = await writeLock.EnterAsync(CancellationToken.None);

        var write = writer.WriteAsync((_, _) => Task.FromResult(true));
        await Task.Delay(50);
        Assert.False(write.IsCompleted);

        held.Dispose();
        Assert.True(await write.WaitAsync(TimeSpan.FromSeconds(10)));
    }
}
