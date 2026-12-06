using System.Globalization;
using Kododo.CultureWay.Core.Model;
using Kododo.CultureWay.Localization;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Kododo.CultureWay.Tests.Unit;

// Marker type for Resources/Unit/ResxSample*.resx.
internal sealed class ResxSample;

// Marker type for Resources/Unit/ResxRegional*.resx: neutral (Title, Bye) and en-GB (Title only).
internal sealed class ResxRegional;

// Marker type for Resources/Unit/ResxChinese*.resx: neutral (Title, Bye, Ok), zh (Title, Bye) and zh-Hant (Title).
internal sealed class ResxChinese;

// Marker type for Resources/Unit/ResxPolish*.resx: neutral (Title, Bye, Ok), pl (Title, Bye, Ok) and pl-PL (Title).
internal sealed class ResxPolish;

public class ResxReadOnlySourceTests
{
    private sealed class FakeLocalizer(
        Dictionary<string, Dictionary<string, string>> stringsByCulture,
        bool throwOnRead = false) : IStringLocalizer
    {
        public bool? IncludeParentCulturesArg { get; private set; }

        public LocalizedString this[string name] => new(name, name);
        public LocalizedString this[string name, params object[] arguments] => new(name, name);

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
        {
            IncludeParentCulturesArg = includeParentCultures;
            if (throwOnRead) throw new InvalidOperationException("boom");

            var culture = CultureInfo.CurrentUICulture.Name;
            return stringsByCulture.TryGetValue(culture, out var strings)
                ? strings.Select(kv => new LocalizedString(kv.Key, kv.Value)).ToList()
                : [];
        }
    }

    private static Dictionary<string, Dictionary<string, string>> Sample() => new()
    {
        ["en"] = new() { ["Title"] = "Hello", ["Bye"] = "Goodbye" },
        ["pl"] = new() { ["Title"] = "Czesc" },
    };

    private static CultureWayOptions Options(params string[] cultures)
        => new() { SupportedCultures = cultures, DefaultCulture = cultures[0] };

    [Fact]
    public async Task GetDefaults_ReturnsStringsForEverySupportedCulture()
    {
        var source = new ResxReadOnlySource(new FakeLocalizer(Sample()), "", Options("en", "pl"));

        var result = await source.GetDefaultsAsync();

        Assert.Equivalent(new[]
        {
            new Translation("Title", "en", "Hello"),
            new Translation("Bye", "en", "Goodbye"),
            new Translation("Title", "pl", "Czesc"),
        }, result, strict: true);
    }

    [Fact]
    public async Task GetDefaults_WithPrefix_PrependsPrefixToKeys()
    {
        var source = new ResxReadOnlySource(new FakeLocalizer(Sample()), "Home", Options("pl"));

        var result = await source.GetDefaultsAsync();

        Assert.Equal("Home.Title", Assert.Single(result).Key);
    }

    [Fact]
    public async Task GetDefaults_WithEmptyPrefix_UsesRawKeys()
    {
        var source = new ResxReadOnlySource(new FakeLocalizer(Sample()), "", Options("pl"));

        var result = await source.GetDefaultsAsync();

        Assert.Equal("Title", Assert.Single(result).Key);
    }

    [Fact]
    public async Task GetDefaults_CultureWithoutResources_ContributesNothing()
    {
        var source = new ResxReadOnlySource(new FakeLocalizer(Sample()), "", Options("de"));

        var result = await source.GetDefaultsAsync();

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetDefaults_DoesNotAskForParentCultures()
    {
        var localizer = new FakeLocalizer(Sample());
        var source = new ResxReadOnlySource(localizer, "", Options("en"));

        await source.GetDefaultsAsync();

        Assert.False(localizer.IncludeParentCulturesArg);
    }

    // Resources/Unit/ResxSample.resx (neutral: Title, Bye) and ResxSample.pl.resx (Title only), read through the
    // same ResourceManagerStringLocalizerFactory that UseResources uses.
    internal static IStringLocalizer RealLocalizer(Type type)
    {
        var factory = new ResourceManagerStringLocalizerFactory(
            Microsoft.Extensions.Options.Options.Create(new LocalizationOptions { ResourcesPath = "Resources" }), NullLoggerFactory.Instance);
        return factory.Create(type);
    }

    [Fact]
    public async Task GetDefaults_RealResx_EachCultureGetsOnlyItsOwnFile()
    {
        var source = new ResxReadOnlySource(RealLocalizer(typeof(ResxSample)), "", Options("en", "pl", "de"));

        var result = await source.GetDefaultsAsync();

        // Without NeutralResourcesLanguage no culture owns the neutral file, pl has no Bye and de has no file.
        Assert.Equivalent(new[] { new Translation("Title", "pl", "Cześć") }, result, strict: true);
    }

    [Fact]
    public async Task GetFiles_RealResx_AddsTheFilesOfParentCulturesAndTheNeutralFile()
    {
        var source = new ResxReadOnlySource(RealLocalizer(typeof(ResxChinese)), "", Options("en", "zh-TW"));

        var result = await source.GetFilesAsync();

        Assert.Equivalent(new[]
        {
            new Translation("Title", "zh-Hant", "您好"),
            new Translation("Title", "zh", "你好"),
            new Translation("Bye", "zh", "再见"),
            new Translation("Title", "", "Hello"),
            new Translation("Bye", "", "Goodbye"),
            new Translation("Ok", "", "OK"),
        }, result, strict: true);
        Assert.Empty(await source.GetDefaultsAsync());
    }

    [Fact]
    public async Task GetFiles_SupportedCultureKeepsItsSpelling()
    {
        var source = new ResxReadOnlySource(new FakeLocalizer(Sample()), "", Options("PL"));

        var result = await source.GetFilesAsync();

        Assert.Contains(new Translation("Title", "PL", "Czesc"), result);
        Assert.Contains(new Translation("Title", "PL", "Czesc"), await source.GetDefaultsAsync());
    }

    [Fact]
    public async Task GetDefaults_RealResx_TypeWithoutResources_ReturnsNothingAndLogs()
    {
        var logger = new ListLogger();
        var source = new ResxReadOnlySource(
            RealLocalizer(typeof(ResxReadOnlySourceTests)), "", Options("en", "pl"), logger: logger, resourceName: "NoResources");

        var result = await source.GetDefaultsAsync();

        Assert.Empty(result);
        Assert.Contains(logger.Messages, m => m.Contains("NoResources"));
    }

    private sealed class ListLogger : ILogger
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Messages.Add(formatter(state, exception));
    }

    [Fact]
    public async Task GetDefaults_RestoresCurrentUICulture()
    {
        var original = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");
            var source = new ResxReadOnlySource(new FakeLocalizer(Sample()), "", Options("en", "pl"));

            await source.GetDefaultsAsync();

            Assert.Equal("de", CultureInfo.CurrentUICulture.Name);
        }
        finally
        {
            CultureInfo.CurrentUICulture = original;
        }
    }

    [Fact]
    public async Task GetDefaults_LocalizerThrows_StillRestoresCurrentUICulture()
    {
        var original = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");
            var source = new ResxReadOnlySource(new FakeLocalizer(Sample(), throwOnRead: true), "", Options("en"));

            await Assert.ThrowsAnyAsync<InvalidOperationException>(() => source.GetDefaultsAsync());
            Assert.Equal("de", CultureInfo.CurrentUICulture.Name);
        }
        finally
        {
            CultureInfo.CurrentUICulture = original;
        }
    }
}
