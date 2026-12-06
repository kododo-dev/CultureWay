using Kododo.CultureWay.Core.Store;
using Kododo.CultureWay.Store;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Kododo.CultureWay.Tests.Unit;

public class InitializeCultureWayTests
{
    private static async Task<CultureWayOptions> InitializeAsync(
        IStore store, string[] cultures, string defaultCulture = "en", ListLoggerProvider? logs = null)
    {
        var builder = Host.CreateApplicationBuilder();
        if (logs is not null)
            builder.Logging.AddProvider(logs);
        builder.Services.AddSingleton(store);
        builder.Services.AddCultureWay(x =>
        {
            x.Options.SupportedCultures = cultures;
            x.Options.DefaultCulture    = defaultCulture;
        });

        using var host = builder.Build();
        await host.InitializeCultureWayAsync();
        return host.Services.GetRequiredService<CultureWayOptions>();
    }

    [Fact]
    public async Task CultureDeletedInEditor_StaysDeletedAfterRestart()
    {
        var store = new InMemoryStore();
        await store.RemoveSupportedCultureAsync("PL");

        var options = await InitializeAsync(store, ["en", "pl", "de"]);

        Assert.Equal(["en", "de"], options.SupportedCultures);
    }

    [Fact]
    public async Task CultureDeletedAndAddedAgain_IsSupported()
    {
        var store = new InMemoryStore();
        await store.RemoveSupportedCultureAsync("pl");
        await store.AddSupportedCultureAsync("pl");

        var options = await InitializeAsync(store, ["en", "pl"]);

        Assert.Equal(["en", "pl"], options.SupportedCultures);
    }

    [Fact]
    public async Task DeletedCulture_ThatIsTheDefaultCulture_IsKept()
    {
        var store = new InMemoryStore();
        await store.RemoveSupportedCultureAsync("en");

        var options = await InitializeAsync(store, ["en", "pl"]);

        Assert.Equal(["en", "pl"], options.SupportedCultures);
    }

    [Fact]
    public async Task CultureDeletedInEditor_IsLoggedAtStartup()
    {
        var store = new InMemoryStore();
        await store.RemoveSupportedCultureAsync("pl");
        var logs = new ListLoggerProvider();

        await InitializeAsync(store, ["en", "pl"], logs: logs);

        Assert.Contains(logs.Messages, m => m.Contains("pl") && m.Contains("deleted in the editor"));
    }

    [Fact]
    public async Task NoDeletedCulture_LogsNothingAboutIt()
    {
        var logs = new ListLoggerProvider();

        await InitializeAsync(new InMemoryStore(), ["en", "pl"], logs: logs);

        Assert.DoesNotContain(logs.Messages, m => m.Contains("deleted in the editor"));
    }

    internal sealed class ListLoggerProvider : ILoggerProvider
    {
        public List<string> Messages { get; } = [];
        public ILogger CreateLogger(string categoryName) => new ListLogger(Messages);
        public void Dispose() { }

        private sealed class ListLogger(List<string> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                lock (messages) messages.Add(formatter(state, exception));
            }
        }
    }
}
