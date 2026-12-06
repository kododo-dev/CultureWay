using Kododo.CultureWay.Core.Store;
using Kododo.CultureWay.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kododo.CultureWay;

public static class HostExtensions
{
    /// <summary>
    /// Initializes the CultureWay store (creates its schema if needed), restores the languages added or deleted at runtime and
    /// loads the translations and the read-only defaults into the cache. Call this after <see cref="IHostBuilder.Build"/>.
    /// </summary>
    public static async Task InitializeCultureWayAsync(this IHost host, CancellationToken cancellationToken = default)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IStore>();
        await store.InitializeAsync(cancellationToken);

        var options = scope.ServiceProvider.GetRequiredService<CultureWayOptions>();

        var persistedCultures = await store.GetSupportedCulturesAsync(cancellationToken);
        if (persistedCultures.Count > 0)
        {
            var missing = persistedCultures
                .Where(c => options.FindCulture(c) is null)
                .Distinct(StringComparer.OrdinalIgnoreCase);
            options.SupportedCultures = [.. options.SupportedCultures, .. missing];
        }

        var persistedDefaultCulture = await store.GetDefaultCultureAsync(cancellationToken);
        if (persistedDefaultCulture is not null)
            options.DefaultCulture = options.FindCulture(persistedDefaultCulture) ?? persistedDefaultCulture;

        // Cultures deleted in the editor stay deleted, even when the startup configuration lists them.
        // The default culture is kept, as the editor does not let it be deleted.
        var removedCultures = await store.GetRemovedCulturesAsync(cancellationToken);
        if (removedCultures.Count > 0)
        {
            var removed = new HashSet<string>(removedCultures, StringComparer.OrdinalIgnoreCase);
            var skipped = options.SupportedCultures.Where(c => removed.Contains(c) && !options.IsDefaultCulture(c)).ToList();
            if (skipped.Count > 0)
            {
                var logger = host.Services.GetService<ILoggerFactory>()?.CreateLogger("Kododo.CultureWay") ?? NullLogger.Instance;
                foreach (var culture in skipped)
                {
                    logger.LogInformation(
                        "The language {Culture} is configured but was deleted in the editor, so it is skipped. Add it again in the editor to bring it back.",
                        culture);
                }
            }
            options.SupportedCultures = [.. options.SupportedCultures.Where(c => !removed.Contains(c) || options.IsDefaultCulture(c))];
        }

        var cache = host.Services.GetRequiredService<TranslationCache>();
        cache.Load(await store.GetAllAsync(cancellationToken));
        // After the cultures are restored: the sources read their defaults for each supported culture.
        await cache.LoadDefaultsAsync(scope.ServiceProvider.GetServices<IReadOnlySource>(), cancellationToken);
    }
}
