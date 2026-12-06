using Kododo.CultureWay.Core.Model;
using Kododo.CultureWay.Core.Store;
using Kododo.CultureWay.Localization;
using Kododo.CultureWay.UI;
using Kododo.CultureWay.UI.API.UpdateTranslations;
using Kododo.CultureWay.UI.DTO;
using Xunit;

namespace Kododo.CultureWay.Tests.Unit;

public class UpdateTranslationsHandlerTests
{
    private sealed class CancelOnSaveStore(CancellationTokenSource request) : IStore
    {
        private readonly List<Translation> _rows = [];

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<Translation>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<IReadOnlyList<Translation>>([.. _rows]);
        }

        public Task SetAsync(IReadOnlyCollection<Translation> translations, CancellationToken cancellationToken = default)
        {
            _rows.AddRange(translations);
            request.Cancel();
            return Task.CompletedTask;
        }

        public Task DeleteAsync(IReadOnlyCollection<(string Key, string Culture)> keys, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    [Fact]
    public async Task Handle_RequestCancelledAfterTheStoreSaved_StillReloadsTheCache()
    {
        using var request = new CancellationTokenSource();
        var cache = new TranslationCache();
        var options = new CultureWayOptions { SupportedCultures = ["en"], DefaultCulture = "en" };
        var handler = new UpdateTranslationsHandler(new CancelOnSaveStore(request), cache, options, new EditorWriteLock(), []);

        await handler.HandleAsync(
            new UpdateTranslations([new TranslationDto("Title", "en", "Shop")], []),
            request.Token);

        Assert.True(cache.TryGetValue("Title", "en", out var value));
        Assert.Equal("Shop", value);
    }
}
