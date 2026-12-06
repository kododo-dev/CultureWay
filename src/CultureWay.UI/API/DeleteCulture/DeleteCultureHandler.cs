using Kododo.CultureWay.Core.Store;
using Kododo.CultureWay.Localization;
using Kododo.Reiho.AspNetCore.API;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Options;

namespace Kododo.CultureWay.UI.API.DeleteCulture;

internal sealed class DeleteCultureHandler(
    IStore store,
    TranslationCache cache,
    CultureWayOptions options,
    IOptions<RequestLocalizationOptions> requestLocalizationOptions,
    IEnumerable<IReadOnlySource> readOnlySources,
    EditorWriteLock writeLock) : IRequestHandler<DeleteCulture>
{
    public async Task HandleAsync(DeleteCulture request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Culture))
            throw RequestException.Invalid("culture", "Culture code must not be empty.");

        using (await writeLock.EnterAsync(cancellationToken))
        {
            var match = options.FindCulture(request.Culture)
                ?? throw RequestException.NotFound($"Culture '{request.Culture}' is not supported.");

            if (options.IsDefaultCulture(match))
                throw RequestException.Conflict("The default culture cannot be deleted.");

            if (options.SupportedCultures.Length <= 1)
                throw RequestException.Conflict("At least one culture must remain.");

            var all = await store.GetAllAsync(cancellationToken);
            var keysToDelete = all
                .Where(t => string.Equals(t.Culture, match, StringComparison.OrdinalIgnoreCase))
                .Select(t => (t.Key, t.Culture))
                .ToArray();

            // The translations go before the culture, so a failure leaves a culture that can be deleted again.
            if (keysToDelete.Length > 0)
                await store.DeleteAsync(keysToDelete, cancellationToken);
            await store.RemoveSupportedCultureAsync(match, cancellationToken);

            options.SupportedCultures = [.. options.SupportedCultures.Where(c => c != match)];
            cache.Load(all.Where(t => !string.Equals(t.Culture, match, StringComparison.OrdinalIgnoreCase)));
            await cache.LoadDefaultsAsync(readOnlySources, CancellationToken.None);
            RequestLocalizationSync.Remove(requestLocalizationOptions.Value, match);
        }
    }
}
