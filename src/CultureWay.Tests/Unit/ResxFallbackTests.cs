using System.Globalization;
using Kododo.CultureWay.Core.Model;
using Kododo.CultureWay.Core.Store;
using Kododo.CultureWay.Localization;
using Kododo.CultureWay.Tests.NeutralEnglish;
using Kododo.CultureWay.UI;
using Kododo.CultureWay.UI.API.AddCulture;
using Kododo.CultureWay.UI.API.ExportTranslations;
using Kododo.CultureWay.UI.API.GetTranslations;
using Kododo.CultureWay.UI.API.UpdateTranslations;
using Kododo.CultureWay.UI.DTO;
using Kododo.CultureWay.UI.ImportExport;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Localization;
using Xunit;

namespace Kododo.CultureWay.Tests.Unit;

/// <summary>
/// UseResources with real .resx files: the localizer must show what a plain <see cref="ResourceManagerStringLocalizer"/>
/// shows, and the editor must tell a culture's own value from one it inherits.
/// </summary>
public class ResxFallbackTests
{
    private sealed class App : IAsyncDisposable
    {
        private readonly IHost _host;
        private readonly Type _type;

        private App(IHost host, Type type)
        {
            _host = host;
            _type = type;
        }

        public CultureWayOptions Options => _host.Services.GetRequiredService<CultureWayOptions>();

        public static async Task<App> StartAsync<T>(string[] cultures, string defaultCulture, params Translation[] stored)
        {
            var builder = Host.CreateApplicationBuilder();
            builder.Services.Configure<LocalizationOptions>(o => o.ResourcesPath = "Resources");
            builder.Services.AddCultureWay(x =>
            {
                x.Options.SupportedCultures = cultures;
                x.Options.DefaultCulture = defaultCulture;
                x.UseResources<T>(prefix: "");
            });
            var host = builder.Build();
            var store = host.Services.GetRequiredService<IStore>();
            if (stored.Length > 0)
                await store.SetAsync(stored);
            await host.InitializeCultureWayAsync();
            return new App(host, typeof(T));
        }

        /// <summary>What the CultureWay localizer shows to a user of <paramref name="culture"/>.</summary>
        public string Runtime(string culture, string key)
            => InCulture(culture, () => _host.Services.GetRequiredService<IStringLocalizerFactory>().Create(_type)[key].Value);

        /// <summary>What a plain ResourceManagerStringLocalizer over the same files shows.</summary>
        public string ResourceManager(string culture, string key)
            => InCulture(culture, () => ResxReadOnlySourceTests.RealLocalizer(_type)[key].Value);

        public async Task<TranslationDto[]> EditorAsync()
        {
            var handler = new GetTranslationsHandler(
                _host.Services.GetRequiredService<IStore>(),
                _host.Services.GetServices<IReadOnlySource>(),
                Options);
            return await handler.HandleAsync(new GetTranslations(), CancellationToken.None);
        }

        /// <summary>The keys of a JSON export of <paramref name="culture"/> limited to the keys missing in <paramref name="missingIn"/>.</summary>
        public async Task<string[]> ExportMissingAsync(string culture, string missingIn)
        {
            var handler = new ExportTranslationsHandler(
                _host.Services.GetRequiredService<IStore>(),
                _host.Services.GetServices<IReadOnlySource>(),
                Options);
            var file = await handler.HandleAsync(new ExportTranslations("json", [culture], null, missingIn), CancellationToken.None);
            Assert.Null(file.Error);
            using var json = System.Text.Json.JsonDocument.Parse(Convert.FromBase64String(file.ContentBase64));
            return json.RootElement.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray();
        }

        public Task<TranslationSnapshot> SnapshotAsync() => TranslationSnapshot.LoadAsync(
            _host.Services.GetRequiredService<IStore>(), _host.Services.GetServices<IReadOnlySource>(), CancellationToken.None);

        public Task SaveAsync(params TranslationDto[] translations)
        {
            var handler = new UpdateTranslationsHandler(
                _host.Services.GetRequiredService<IStore>(),
                _host.Services.GetRequiredService<TranslationCache>(),
                Options,
                new EditorWriteLock(),
                _host.Services.GetServices<IReadOnlySource>());
            return handler.HandleAsync(new UpdateTranslations(translations, []), CancellationToken.None);
        }

        public async Task<IReadOnlyList<Translation>> StoredAsync()
            => await _host.Services.GetRequiredService<IStore>().GetAllAsync();

        public Task AddCultureAsync(string culture)
        {
            var handler = new AddCultureHandler(
                _host.Services.GetRequiredService<IStore>(),
                Options,
                Microsoft.Extensions.Options.Options.Create(new RequestLocalizationOptions()),
                _host.Services.GetRequiredService<TranslationCache>(),
                _host.Services.GetServices<IReadOnlySource>(),
                new EditorWriteLock());
            return handler.HandleAsync(new AddCulture(culture), CancellationToken.None);
        }

        public void AssertRuntimeIsResourceManager(params string[] keys)
        {
            foreach (var culture in Options.SupportedCultures)
            foreach (var key in keys)
                Assert.True(ResourceManager(culture, key) == Runtime(culture, key), $"{key} [{culture}]: {ResourceManager(culture, key)} != {Runtime(culture, key)}");
        }

        private static string InCulture(string culture, Func<string> read)
        {
            var original = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
                return read();
            }
            finally
            {
                CultureInfo.CurrentUICulture = original;
            }
        }

        public async ValueTask DisposeAsync()
        {
            await Task.CompletedTask;
            _host.Dispose();
        }
    }

    private static TranslationDto Pair(TranslationDto[] editor, string key, string culture)
        => Assert.Single(editor, t => t.Key == key && t.Culture == culture);

    private static void AssertOwn(TranslationDto pair, string value)
    {
        Assert.False(pair.IsInherited);
        Assert.Equal(value, pair.Value);
        Assert.True(pair.HasExternalDefault);
        Assert.Equal(value, pair.ExternalDefaultValue);
    }

    private static void AssertInherited(TranslationDto pair, string value, string from)
    {
        Assert.True(pair.IsInherited);
        Assert.Equal("", pair.Value);
        Assert.False(pair.HasExternalDefault);
        Assert.Equal(value, pair.InheritedValue);
        Assert.Equal(from, pair.InheritedFrom);
    }

    [Fact]
    public async Task NeutralFileWithoutNeutralLanguage_FillsTheGapsAtRuntime_AndIsInheritedInTheEditor()
    {
        // ResxSample.resx (English, no NeutralResourcesLanguage) and ResxSample.pl.resx without Bye.
        await using var app = await App.StartAsync<ResxSample>(["pl", "en"], "pl");

        Assert.Equal("Goodbye", app.Runtime("pl", "Bye"));
        Assert.Equal("Cześć", app.Runtime("pl", "Title"));
        Assert.Equal("Hello", app.Runtime("en", "Title"));
        app.AssertRuntimeIsResourceManager("Title", "Bye");

        var editor = await app.EditorAsync();
        AssertOwn(Pair(editor, "Title", "pl"), "Cześć");
        AssertInherited(Pair(editor, "Bye", "pl"), "Goodbye", "");
        // No file is known to be English, so en inherits every value and counts them as missing.
        AssertInherited(Pair(editor, "Title", "en"), "Hello", "");
        AssertInherited(Pair(editor, "Bye", "en"), "Goodbye", "");
    }

    [Fact]
    public async Task ExportOfMissingValues_IncludesTheInheritedOnes()
    {
        await using var app = await App.StartAsync<NeutralEnglishSample>(["pl", "en"], "pl");

        // Bye is only in the neutral (English) file, so pl misses it.
        var missingInPl = await app.ExportMissingAsync("en", "pl");
        var missingInEn = await app.ExportMissingAsync("pl", "en");

        Assert.Equal(["Bye"], missingInPl);
        Assert.Empty(missingInEn);
    }

    [Fact]
    public async Task Snapshot_KnowsTheKeysOfTheNeutralFile_ButNotAsValuesOfALanguage()
    {
        await using var app = await App.StartAsync<ResxSample>(["pl", "en"], "pl");

        var snapshot = await app.SnapshotAsync();

        Assert.Equal(new[] { "Bye", "Title" }, snapshot.Keys.Order(StringComparer.Ordinal).ToArray());
        Assert.Null(snapshot.Get("Bye", "pl"));
        Assert.Null(snapshot.Get("Title", "en"));
        Assert.Equal("Cześć", snapshot.Get("Title", "pl"));
    }

    [Fact]
    public async Task ValueEqualToTheInheritedOne_IsStored_WhileOneEqualToTheOwnFileIsNot()
    {
        await using var app = await App.StartAsync<NeutralEnglishSample>(["pl", "en"], "pl");

        // Saving the inherited text confirms it as the language's own translation; the own .resx value needs no copy.
        await app.SaveAsync(new TranslationDto("Bye", "pl", "Goodbye"), new TranslationDto("Title", "pl", "Cześć"));

        var stored = await app.StoredAsync();
        Assert.Equal([new Translation("Bye", "pl", "Goodbye")], stored);
        var bye = Pair(await app.EditorAsync(), "Bye", "pl");
        Assert.False(bye.IsInherited);
        Assert.Equal("Goodbye", bye.Value);
        Assert.Equal("Goodbye", app.Runtime("pl", "Bye"));
    }

    [Fact]
    public async Task NeutralLanguageAttribute_MakesTheNeutralFileTheLanguagesOwn()
    {
        // NeutralEnglishSample.resx in an assembly with <NeutralLanguage>en</NeutralLanguage>, and a pl file without Bye.
        await using var app = await App.StartAsync<NeutralEnglishSample>(["pl", "en", "en-US"], "pl");

        Assert.Equal("Goodbye", app.Runtime("pl", "Bye"));
        app.AssertRuntimeIsResourceManager("Title", "Bye");

        var editor = await app.EditorAsync();
        AssertOwn(Pair(editor, "Title", "en"), "Hello");
        AssertOwn(Pair(editor, "Bye", "en"), "Goodbye");
        AssertOwn(Pair(editor, "Title", "pl"), "Cześć");
        AssertInherited(Pair(editor, "Bye", "pl"), "Goodbye", "");
        AssertInherited(Pair(editor, "Title", "en-US"), "Hello", "en");
    }

    [Fact]
    public async Task RegionalCultures_InheritTheFileOfTheirLanguage()
    {
        await using var app = await App.StartAsync<ResxSample>(["en-US", "pl-PL"], "en-US");

        Assert.Equal("Cześć", app.Runtime("pl-PL", "Title"));
        Assert.Equal("Goodbye", app.Runtime("pl-PL", "Bye"));
        app.AssertRuntimeIsResourceManager("Title", "Bye");

        var editor = await app.EditorAsync();
        AssertInherited(Pair(editor, "Title", "pl-PL"), "Cześć", "pl");
        AssertInherited(Pair(editor, "Bye", "pl-PL"), "Goodbye", "");
        AssertInherited(Pair(editor, "Title", "en-US"), "Hello", "");
    }

    [Fact]
    public async Task ParentFiles_AreMerged_AsResourceManagerDoes()
    {
        // zh-TW has no file; zh-Hant has Title, zh has Title and Bye, the neutral file has all three.
        await using var app = await App.StartAsync<ResxChinese>(["en", "zh-TW"], "en");

        Assert.Equal("您好", app.Runtime("zh-TW", "Title"));
        Assert.Equal("再见", app.Runtime("zh-TW", "Bye"));
        Assert.Equal("OK", app.Runtime("zh-TW", "Ok"));
        app.AssertRuntimeIsResourceManager("Title", "Bye", "Ok");

        var editor = await app.EditorAsync();
        AssertInherited(Pair(editor, "Title", "zh-TW"), "您好", "zh-Hant");
        AssertInherited(Pair(editor, "Bye", "zh-TW"), "再见", "zh");
        AssertInherited(Pair(editor, "Ok", "zh-TW"), "OK", "");
    }

    [Fact]
    public async Task PartialRegionalFile_FallsBackToTheFileOfItsLanguage()
    {
        // ResxPolish.pl-PL.resx has only Title, ResxPolish.pl.resx has all keys.
        await using var app = await App.StartAsync<ResxPolish>(["en", "pl-PL"], "en");

        Assert.Equal("Dzień dobry", app.Runtime("pl-PL", "Title"));
        Assert.Equal("Do widzenia", app.Runtime("pl-PL", "Bye"));
        Assert.Equal("Dobrze", app.Runtime("pl-PL", "Ok"));
        app.AssertRuntimeIsResourceManager("Title", "Bye", "Ok");

        var editor = await app.EditorAsync();
        AssertOwn(Pair(editor, "Title", "pl-PL"), "Dzień dobry");
        AssertInherited(Pair(editor, "Bye", "pl-PL"), "Do widzenia", "pl");
        AssertInherited(Pair(editor, "Ok", "pl-PL"), "Dobrze", "pl");
    }

    [Fact]
    public async Task AddingALanguage_DoesNotChangeTheOthers()
    {
        await using var app = await App.StartAsync<ResxSample>(["pl", "en"], "pl");
        string[] keys = ["Title", "Bye"];
        var runtimeBefore = keys.SelectMany(k => new[] { app.Runtime("pl", k), app.Runtime("en", k) }).ToArray();
        var editorBefore = await app.EditorAsync();

        await app.AddCultureAsync("de");

        Assert.Equal(runtimeBefore, keys.SelectMany(k => new[] { app.Runtime("pl", k), app.Runtime("en", k) }).ToArray());
        var editorAfter = await app.EditorAsync();
        Assert.Equal(editorBefore, editorAfter.Where(t => t.Culture != "de").ToArray());
        AssertInherited(Pair(editorAfter, "Title", "de"), "Hello", "");
        app.AssertRuntimeIsResourceManager("Title", "Bye");
    }

    [Fact]
    public async Task StoredValue_OverridesTheFileOfItsCulture_AndIsInheritedByRegionalCultures()
    {
        await using var app = await App.StartAsync<ResxSample>(
            ["en", "pl", "pl-PL"], "en", new Translation("Title", "pl", "Witaj"));

        Assert.Equal("Witaj", app.Runtime("pl", "Title"));
        Assert.Equal("Witaj", app.Runtime("pl-PL", "Title"));

        var editor = await app.EditorAsync();
        var pl = Pair(editor, "Title", "pl");
        Assert.Equal("Witaj", pl.Value);
        Assert.Equal("Cześć", pl.ExternalDefaultValue);
        AssertInherited(Pair(editor, "Title", "pl-PL"), "Witaj", "pl");
    }

    [Fact]
    public async Task DefaultCultureInTheStore_ComesAfterTheFilesOfTheUsersLanguage()
    {
        // A value saved for the default language does not replace the user's own .resx text or the neutral file.
        await using var app = await App.StartAsync<ResxSample>(
            ["pl", "en"], "pl",
            new Translation("Bye", "pl", "Pa"),
            new Translation("Title", "en", "Hi!"),
            new Translation("Only", "pl", "Tylko w bazie"));

        Assert.Equal("Pa", app.Runtime("pl", "Bye"));
        Assert.Equal("Goodbye", app.Runtime("en", "Bye"));
        Assert.Equal("Hi!", app.Runtime("en", "Title"));
        Assert.Equal("Cześć", app.Runtime("pl", "Title"));
        Assert.Equal("Tylko w bazie", app.Runtime("en", "Only"));
    }
}
