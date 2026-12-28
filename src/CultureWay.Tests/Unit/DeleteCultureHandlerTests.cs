using Kododo.CultureWay.Core.Model;
using Kododo.CultureWay.Core.Store;
using Kododo.CultureWay.Localization;
using Kododo.CultureWay.UI.API.DeleteCulture;
using Kododo.CultureWay.UI;
using Kododo.Reiho.AspNetCore.API;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Kododo.CultureWay.Tests.Unit;

public class DeleteCultureHandlerTests
{
    private static DeleteCultureHandler CreateHandler(
        IStore store,
        CultureWayOptions options,
        RequestLocalizationOptions? requestLocalizationOptions = null)
        => new(store, new TranslationCache(), options, Options.Create(requestLocalizationOptions ?? new RequestLocalizationOptions()), [], new EditorWriteLock());

    [Fact]
    public async Task Handle_ExistingNonDefaultCulture_RemovesFromOptions()
    {
        var options = new CultureWayOptions { SupportedCultures = ["en", "fr"], DefaultCulture = "en" };
        var store = Substitute.For<IStore>();
        store.GetAllAsync().Returns(new List<Translation>());
        var handler = CreateHandler(store, options);

        await handler.HandleAsync(new DeleteCulture("fr"), CancellationToken.None);

        Assert.DoesNotContain("fr", options.SupportedCultures);
    }

    [Fact]
    public async Task Handle_ExistingNonDefaultCulture_Succeeds()
    {
        var options = new CultureWayOptions { SupportedCultures = ["en", "fr"], DefaultCulture = "en" };
        var store = Substitute.For<IStore>();
        store.GetAllAsync().Returns(new List<Translation>());
        var handler = CreateHandler(store, options);

        await handler.HandleAsync(new DeleteCulture("fr"), CancellationToken.None);
    }

    [Fact]
    public async Task Handle_ExistingNonDefaultCulture_RemovedFromStore()
    {
        var options = new CultureWayOptions { SupportedCultures = ["en", "fr"], DefaultCulture = "en" };
        var store = Substitute.For<IStore>();
        store.GetAllAsync().Returns(new List<Translation>());
        var handler = CreateHandler(store, options);

        await handler.HandleAsync(new DeleteCulture("fr"), CancellationToken.None);

        await store.Received(1).DeleteCultureAsync("fr", Arg.Any<CancellationToken>());
    }

    private sealed class FailingStore : IStore
    {
        public List<Translation> Rows { get; } = [new("Hello", "en", "Hello"), new("Hello", "fr", "Bonjour")];
        public Task InitializeAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<IReadOnlyList<Translation>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Translation>>([.. Rows]);
        public Task DeleteAsync(IReadOnlyCollection<(string Key, string Culture)> keys, CancellationToken cancellationToken)
        {
            Rows.RemoveAll(t => keys.Contains((t.Key, t.Culture)));
            return Task.CompletedTask;
        }
        public Task SetAsync(IReadOnlyCollection<Translation> translations, CancellationToken cancellationToken)
        {
            Rows.AddRange(translations);
            return Task.CompletedTask;
        }
        public Task RemoveSupportedCultureAsync(string culture, CancellationToken cancellationToken) =>
            throw new InvalidOperationException();
    }

    [Fact]
    public async Task NonTransactionalStoreRestoresTranslationsOnFailure()
    {
        var store = new FailingStore();
        var options = new CultureWayOptions { SupportedCultures = ["en", "fr"], DefaultCulture = "en" };
        var handler = CreateHandler(store, options);
        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.HandleAsync(new DeleteCulture("fr"), CancellationToken.None));
        Assert.Equal(["Hello", "Bonjour"], store.Rows.Select(t => t.Value));
        Assert.Contains("fr", options.SupportedCultures);
    }

    [Fact]
    public async Task FailedDeleteRefreshesCacheAndKeepsCultureActive()
    {
        var options = new CultureWayOptions { SupportedCultures = ["en", "fr"], DefaultCulture = "en" };
        var store = Substitute.For<IStore>();
        store.GetAllAsync().Returns([new Translation("Hello", "fr", "Bonjour")]);
        store.DeleteCultureAsync("fr").Returns(Task.FromException(new InvalidOperationException()));
        var cache = new TranslationCache();
        var handler = new DeleteCultureHandler(store, cache, options, Options.Create(new RequestLocalizationOptions()), [], new EditorWriteLock());

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.HandleAsync(new DeleteCulture("fr"), CancellationToken.None));

        Assert.Contains("fr", options.SupportedCultures);
        Assert.True(cache.TryGetValue("Hello", "fr", out var value));
        Assert.Equal("Bonjour", value);
    }

    [Fact]
    public async Task Handle_ExistingCulture_SyncedOutOfRequestLocalizationOptions()
    {
        var requestLocalizationOptions = new RequestLocalizationOptions();
        requestLocalizationOptions.AddSupportedCultures("en", "fr");
        requestLocalizationOptions.AddSupportedUICultures("en", "fr");
        var options = new CultureWayOptions { SupportedCultures = ["en", "fr"], DefaultCulture = "en" };
        var store = Substitute.For<IStore>();
        store.GetAllAsync().Returns(new List<Translation>());
        var handler = CreateHandler(store, options, requestLocalizationOptions);

        await handler.HandleAsync(new DeleteCulture("fr"), CancellationToken.None);

        Assert.DoesNotContain(requestLocalizationOptions.SupportedCultures!, c => c.Name == "fr");
        Assert.DoesNotContain(requestLocalizationOptions.SupportedUICultures!, c => c.Name == "fr");
    }

    [Fact]
    public async Task Handle_EmptyCulture_ThrowsBadRequest()
    {
        var options = new CultureWayOptions { SupportedCultures = ["en", "fr"], DefaultCulture = "en" };
        var handler = CreateHandler(Substitute.For<IStore>(), options);

        var e = await Assert.ThrowsAsync<RequestException>(() => handler.HandleAsync(new DeleteCulture(""), CancellationToken.None));

        Assert.Equal(StatusCodes.Status400BadRequest, e.StatusCode);
    }

    [Fact]
    public async Task Handle_UnsupportedCulture_ThrowsNotFound()
    {
        var options = new CultureWayOptions { SupportedCultures = ["en", "fr"], DefaultCulture = "en" };
        var handler = CreateHandler(Substitute.For<IStore>(), options);

        var e = await Assert.ThrowsAsync<RequestException>(() => handler.HandleAsync(new DeleteCulture("de"), CancellationToken.None));

        Assert.Equal(StatusCodes.Status404NotFound, e.StatusCode);
    }

    [Fact]
    public async Task Handle_DefaultCulture_ThrowsConflict()
    {
        var options = new CultureWayOptions { SupportedCultures = ["en", "fr"], DefaultCulture = "en" };
        var handler = CreateHandler(Substitute.For<IStore>(), options);

        var e = await Assert.ThrowsAsync<RequestException>(() => handler.HandleAsync(new DeleteCulture("en"), CancellationToken.None));

        Assert.Equal(StatusCodes.Status409Conflict, e.StatusCode);
        Assert.Contains("en", options.SupportedCultures);
    }

    [Fact]
    public async Task Handle_LastRemainingCulture_ThrowsConflict()
    {
        var options = new CultureWayOptions { SupportedCultures = ["en"], DefaultCulture = "pl" };
        var handler = CreateHandler(Substitute.For<IStore>(), options);

        var e = await Assert.ThrowsAsync<RequestException>(() => handler.HandleAsync(new DeleteCulture("en"), CancellationToken.None));

        Assert.Equal(StatusCodes.Status409Conflict, e.StatusCode);
        Assert.Contains("en", options.SupportedCultures);
    }

    [Fact]
    public async Task Handle_UnsupportedCulture_DoesNotTouchStore()
    {
        var options = new CultureWayOptions { SupportedCultures = ["en", "fr"], DefaultCulture = "en" };
        var store = Substitute.For<IStore>();
        var handler = CreateHandler(store, options);

        await Assert.ThrowsAsync<RequestException>(() => handler.HandleAsync(new DeleteCulture("de"), CancellationToken.None));

        await store.DidNotReceive().DeleteCultureAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
