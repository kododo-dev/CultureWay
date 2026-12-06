using Kododo.CultureWay.Core.Store;
using Kododo.Reiho.AspNetCore.API;

namespace Kododo.CultureWay.UI.API.SetDefaultCulture;

internal sealed class SetDefaultCultureHandler(
    IStore store,
    CultureWayOptions options,
    EditorWriteLock writeLock) : IRequestHandler<SetDefaultCulture>
{
    public async Task HandleAsync(SetDefaultCulture request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Culture))
            throw RequestException.Invalid("culture", "Culture code must not be empty.");

        using (await writeLock.EnterAsync(cancellationToken))
        {
            var match = options.FindCulture(request.Culture)
                ?? throw RequestException.NotFound($"Culture '{request.Culture}' is not supported.");

            if (options.IsDefaultCulture(match))
                return;

            await store.SetDefaultCultureAsync(match, cancellationToken);
            options.DefaultCulture = match;
        }
    }
}
