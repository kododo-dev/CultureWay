using Kododo.CultureWay.Core.Model;
using Kododo.CultureWay.Core.Store;
using Kododo.CultureWay.UI.API.GetTranslations;
using NSubstitute;
using Xunit;

namespace Kododo.CultureWay.Tests.Unit;

public class GetTranslationsHandlerTests
{
    private static readonly CultureWayOptions Options = new() { SupportedCultures = ["en", "pl"], DefaultCulture = "en" };

    [Fact]
    public async Task Handle_EmptyStore_ReturnsEmptyArray()
    {
        var store = Substitute.For<IStore>();
        store.GetAllAsync().Returns(new List<Translation>());
        var handler = new GetTranslationsHandler(store, [], Options);

        var result = await handler.HandleAsync(new GetTranslations(), CancellationToken.None);

        Assert.Empty(result);
    }

    [Fact]
    public async Task Handle_ReturnsAllTranslationsMappedToDto()
    {
        var store = Substitute.For<IStore>();
        store.GetAllAsync().Returns(new List<Translation>
        {
            new("Hello", "en", "Hello World"),
            new("Hello", "pl", "Witaj Świecie"),
        });
        var handler = new GetTranslationsHandler(store, [], Options);

        var result = await handler.HandleAsync(new GetTranslations(), CancellationToken.None);

        Assert.Equal(2, result.Count());
        Assert.Contains(result, t => t.Key == "Hello" && t.Culture == "en" && t.Value == "Hello World");
        Assert.Contains(result, t => t.Key == "Hello" && t.Culture == "pl" && t.Value == "Witaj Świecie");
    }

    [Fact]
    public async Task Handle_SortsByKeyThenCulture()
    {
        var store = Substitute.For<IStore>();
        store.GetAllAsync().Returns(new List<Translation>
        {
            new("Zebra", "pl", "z-pl"),
            new("Apple", "en", "a-en"),
            new("Apple", "pl", "a-pl"),
            new("Banana", "en", "b-en"),
        });
        var handler = new GetTranslationsHandler(store, [], Options);

        var result = await handler.HandleAsync(new GetTranslations(), CancellationToken.None);

        Assert.Equal(
            [
                ("Apple", "en"),
                ("Apple", "pl"),
                ("Banana", "en"),
                ("Zebra", "pl"),
            ],
            result.Select(t => (t.Key, t.Culture)));
    }

    [Fact]
    public async Task Handle_SortingIsCaseInsensitive()
    {
        var store = Substitute.For<IStore>();
        store.GetAllAsync().Returns(new List<Translation>
        {
            new("apple", "en", "1"),
            new("Apple", "en", "2"),
        });
        var handler = new GetTranslationsHandler(store, [], Options);

        var result = await handler.HandleAsync(new GetTranslations(), CancellationToken.None);

        Assert.Equal(2, result.Count());
    }

    [Fact]
    public async Task Handle_PairStoredInTwoSpellingsOfTheCulture_ReturnsItOnce()
    {
        var store = Substitute.For<IStore>();
        store.GetAllAsync().Returns(new List<Translation>
        {
            new("Hello", "pl-pl", "Old"),
            new("Hello", "pl-PL", "New"),
        });
        var handler = new GetTranslationsHandler(store, [], Options);

        var result = await handler.HandleAsync(new GetTranslations(), CancellationToken.None);

        Assert.Equal("Old", Assert.Single(result).Value);
    }

    [Fact]
    public async Task Handle_CultureSpelledOtherwiseInTheStore_IsReturnedAsConfigured()
    {
        var store = Substitute.For<IStore>();
        store.GetAllAsync().Returns(new List<Translation> { new("Hello", "pl-pl", "Cześć") });
        var source = Substitute.For<IReadOnlySource>();
        source.GetDefaultsAsync(Arg.Any<CancellationToken>()).Returns(
            Task.FromResult<IReadOnlyList<Translation>>([new Translation("Hello", "PL-pl", "Witaj"), new Translation("Bye", "pl-PL", "Pa")]));
        var options = new CultureWayOptions { SupportedCultures = ["en", "pl-PL"], DefaultCulture = "en" };
        var handler = new GetTranslationsHandler(store, [source], options);

        var result = await handler.HandleAsync(new GetTranslations(), CancellationToken.None);

        var hello = Assert.Single(result, t => t.Key == "Hello");
        Assert.Equal("pl-PL", hello.Culture);
        Assert.Equal("Cześć", hello.Value);
        Assert.True(hello.HasExternalDefault);
        Assert.Equal("Witaj", hello.ExternalDefaultValue);
        Assert.Equal("pl-PL", Assert.Single(result, t => t.Key == "Bye").Culture);
    }

    [Fact]
    public async Task Handle_CultureNotSupported_KeepsTheStoreSpelling()
    {
        var store = Substitute.For<IStore>();
        store.GetAllAsync().Returns(new List<Translation> { new("Hello", "de-de", "Hallo") });
        var handler = new GetTranslationsHandler(store, [], Options);

        var result = await handler.HandleAsync(new GetTranslations(), CancellationToken.None);

        Assert.Equal("de-de", Assert.Single(result).Culture);
    }
}
