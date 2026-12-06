using System.Globalization;
using Kododo.CultureWay.Core.Store;
using Kododo.CultureWay.Localization;
using Kododo.Reiho.AspNetCore.API;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Options;

namespace Kododo.CultureWay.UI.API.AddCulture;

internal sealed class AddCultureHandler(
    IStore store,
    CultureWayOptions options,
    IOptions<RequestLocalizationOptions> requestLocalizationOptions,
    TranslationCache cache,
    IEnumerable<IReadOnlySource> readOnlySources,
    EditorWriteLock writeLock) : IRequestHandler<AddCulture>
{
    public async Task HandleAsync(AddCulture request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Culture))
            throw RequestException.Invalid("culture", "Culture code must not be empty.");

        CultureInfo cultureInfo;
        try
        {
            cultureInfo = CultureInfo.GetCultureInfo(request.Culture.Trim());
        }
        catch (CultureNotFoundException)
        {
            throw RequestException.Invalid("culture", $"'{request.Culture}' is not a valid culture code.");
        }

        using (await writeLock.EnterAsync(cancellationToken))
        {
            if (options.FindCulture(cultureInfo.Name) is not null)
                throw RequestException.Conflict($"Culture '{cultureInfo.Name}' is already supported.");

            // The store first: when it fails, the culture is not added in memory either.
            await store.AddSupportedCultureAsync(cultureInfo.Name, cancellationToken);
            options.SupportedCultures = [.. options.SupportedCultures, cultureInfo.Name];
            RequestLocalizationSync.Sync(requestLocalizationOptions.Value, [cultureInfo.Name]);
            await cache.LoadDefaultsAsync(readOnlySources, CancellationToken.None);
        }
    }
}
