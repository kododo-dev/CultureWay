using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Kododo.CultureWay.Core.Model;
using Kododo.CultureWay.Core.Store;
using Kododo.CultureWay.UI;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using NSubstitute;
using Xunit;

namespace Kododo.CultureWay.Tests.Integration;

public class ReadOnlySourceApiTests : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public async ValueTask InitializeAsync()
    {
        var source = Substitute.For<IReadOnlySource>();
        source.GetDefaultsAsync(Arg.Any<CancellationToken>()).Returns(
            Task.FromResult<IReadOnlyList<Translation>>(
            [
                new Translation("App.Title", "en", "Title"),
                new Translation("App.Title", "pl", "Tytul"),
            ]));

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddCultureWay(x =>
        {
            x.Options.SupportedCultures = ["en", "pl"];
            x.Options.DefaultCulture = "en";
            x.AddEditor();
            x.Services.AddSingleton(source);
        });

        _app = builder.Build();
        _app.UseCultureWay("/translations").AllowAnonymous();
        await _app.InitializeCultureWayAsync();
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task GetTranslations_IncludesSourceKeysWithExternalDefault()
    {
        var result = await FetchTranslations();

        Assert.Equal(2, result.Count());
        Assert.All(result, t => Assert.True(t.HasExternalDefault));
        Assert.Equal("Tytul", result.Single(t => t.Culture == "pl").Value);
    }

    [Fact]
    public async Task UpdateTranslations_OverrideSourceValue_ReturnsOverrideAndKeepsDefault()
    {
        await PostUpdate(translations: [("App.Title", "en", "Custom")]);

        var en = (await FetchTranslations()).Single(t => t.Culture == "en");

        Assert.Equal("Custom", en.Value);
        Assert.True(en.HasExternalDefault);
        Assert.Equal("Title", en.ExternalDefaultValue);
    }

    [Fact]
    public async Task UpdateTranslations_DeleteOverride_RestoresSourceValue()
    {
        await PostUpdate(translations: [("App.Title", "en", "Custom")]);

        await PostUpdate(keysToDelete: [("App.Title", "en")]);

        var en = (await FetchTranslations()).Single(t => t.Culture == "en");
        Assert.Equal("Title", en.Value);
        Assert.True(en.HasExternalDefault);
    }

    [Fact]
    public void Localizer_WithoutAStoreValue_ReadsTheSourceValue()
    {
        Assert.Equal("Title", Localize("App.Title", "en"));
        Assert.Equal("Tytul", Localize("App.Title", "pl"));
    }

    [Fact]
    public async Task Localizer_AfterTheOverrideIsDeleted_ReadsTheSourceValueAgain()
    {
        await PostUpdate(translations: [("App.Title", "en", "Custom")]);
        Assert.Equal("Custom", Localize("App.Title", "en"));

        await PostUpdate(keysToDelete: [("App.Title", "en")]);

        Assert.Equal("Title", Localize("App.Title", "en"));
    }

    private string Localize(string key, string culture)
    {
        var previous = System.Globalization.CultureInfo.CurrentUICulture;
        System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo(culture);
        try
        {
            return _app.Services.GetRequiredService<IStringLocalizerFactory>().Create("", "")[key].Value;
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentUICulture = previous;
        }
    }

    [Fact]
    public async Task UpdateTranslations_ValueEqualToSourceDefault_IsNotStored()
    {
        await PostUpdate(translations: [("App.Title", "en", "Title")]);

        Assert.Empty(await _app.Services.GetRequiredService<IStore>().GetAllAsync());
    }

    [Fact]
    public async Task UpdateTranslations_OverrideSetBackToSourceDefault_RemovesTheOverride()
    {
        await PostUpdate(translations: [("App.Title", "en", "Custom")]);

        await PostUpdate(translations: [("App.Title", "en", "Title")]);

        Assert.Empty(await _app.Services.GetRequiredService<IStore>().GetAllAsync());
    }

    [Fact]
    public async Task UpdateTranslations_ExpectedSourceDefault_IsNotAConflict()
    {
        var response = await PostUpdate(
            translations: [("App.Title", "en", "Custom")],
            expected: [("App.Title", "en", "Title")]);

        Assert.Equal(System.Net.HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task UpdateTranslations_DeleteKeyWithoutOverride_SourceKeyStillReturned()
    {
        await PostUpdate(keysToDelete: [("App.Title", "en"), ("App.Title", "pl")]);

        var result = await FetchTranslations();

        Assert.Equal(2, result.Count());
    }

    private async Task<TranslationResponse[]> FetchTranslations()
    {
        var response = await _client.PostAsJsonAsync("/translations/api/GetTranslations", new { });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TranslationResponse[]>(JsonOpts))!;
    }

    private Task<HttpResponseMessage> PostUpdate(
        (string Key, string Culture, string Value)[]? translations = null,
        (string Key, string Culture)[]? keysToDelete = null,
        (string Key, string Culture, string? Value)[]? expected = null)
    {
        var payload = new
        {
            Translations = (translations ?? []).Select(t => new { t.Key, t.Culture, t.Value }).ToArray(),
            KeysToDelete = (keysToDelete ?? []).Select(k => new { k.Key, k.Culture }).ToArray(),
            Expected = expected?.Select(e => new { e.Key, e.Culture, e.Value }).ToArray(),
        };
        return _client.PostAsync(
            "/translations/api/UpdateTranslations",
            new StringContent(JsonSerializer.Serialize(payload, JsonOpts), Encoding.UTF8, "application/json"));
    }

    private sealed record TranslationResponse(
        string Key, string Culture, string Value, bool HasExternalDefault, string? ExternalDefaultValue);
}
