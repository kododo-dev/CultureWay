using System.Globalization;
using System.Resources;
using Kododo.CultureWay.Core.Model;
using Kododo.CultureWay.Core.Store;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kododo.CultureWay.Localization;

/// <summary>
/// Reads the strings of one .resx family, each file on its own (<c>GetAllStrings(includeParentCultures: false)</c>).
/// <see cref="GetDefaultsAsync"/> gives each supported culture the strings of its own file only (<c>Foo.pl.resx</c>
/// for <c>pl</c>). <see cref="GetFilesAsync"/> also gives the files the .resx fallback reads after them: those of the
/// parent cultures (<c>Foo.zh-Hant.resx</c> and <c>Foo.zh.resx</c> for <c>zh-TW</c>) and the neutral file
/// (<c>Foo.resx</c>, culture <c>""</c>), so the localizer and the editor can follow the same chain as
/// <c>ResourceManager</c>.
/// </summary>
internal sealed class ResxReadOnlySource(
    IStringLocalizer localizer,
    string prefix,
    CultureWayOptions options,
    ILogger? logger = null,
    string? resourceName = null) : IReadOnlySource
{
    private readonly ILogger _logger = logger ?? NullLogger.Instance;
    private int _missingLogged;

    /// <summary>The strings of the supported cultures' own files.</summary>
    public async Task<IReadOnlyList<Translation>> GetDefaultsAsync(CancellationToken cancellationToken = default)
    {
        var files = await GetFilesAsync(cancellationToken);
        return files.Where(t => options.FindCulture(t.Culture) is not null).ToList();
    }

    /// <summary>
    /// The strings of the files of the supported cultures, of their parent cultures and of the neutral file
    /// (culture <c>""</c>), each under the culture of its file. A supported culture is spelled as configured.
    /// </summary>
    internal Task<IReadOnlyList<Translation>> GetFilesAsync(CancellationToken cancellationToken = default)
    {
        var result = new List<Translation>();
        var originalUiCulture = CultureInfo.CurrentUICulture;
        var anyResources = false;

        try
        {
            var read = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // The supported cultures first, so they keep the spelling they are configured with.
            var cultures = options.SupportedCultures
                .Concat(options.SupportedCultures.SelectMany(Parents))
                .Append("");
            foreach (var culture in cultures)
            {
                if (!read.Add(culture))
                    continue;

                var info = culture.Length == 0 ? CultureInfo.InvariantCulture : Info(culture);
                if (info is null)
                    continue;

                var strings = Read(info);
                if (strings is null)
                    continue;

                anyResources = true;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var entry in strings)
                {
                    if (seen.Add(entry.Name))
                        result.Add(new Translation(Key(entry.Name), culture, entry.Value));
                }
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = originalUiCulture;
        }

        if (!anyResources && Interlocked.Exchange(ref _missingLogged, 1) == 0)
            _logger.LogWarning("No .resx resources were found for {Resource}; UseResources adds no translations for it.", resourceName ?? prefix);

        return Task.FromResult<IReadOnlyList<Translation>>(result);
    }

    /// <summary>The parent cultures, nearest first, without the invariant culture.</summary>
    private static IEnumerable<string> Parents(string culture)
    {
        for (var parent = Info(culture)?.Parent; parent is not null && !string.IsNullOrEmpty(parent.Name); parent = parent.Parent)
            yield return parent.Name;
    }

    private static CultureInfo? Info(string culture)
    {
        try
        {
            return string.IsNullOrWhiteSpace(culture) ? null : CultureInfo.GetCultureInfo(culture.Trim());
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }

    private string Key(string name) => string.IsNullOrEmpty(prefix) ? name : $"{prefix}.{name}";

    /// <summary>
    /// The strings of exactly this culture's file, or <c>null</c> when there is no such file. With
    /// <see cref="NeutralResourcesLanguageAttribute"/> the file of the neutral language is the neutral file.
    /// </summary>
    private List<LocalizedString>? Read(CultureInfo culture)
    {
        // GetAllStrings() has no culture parameter and reads CurrentUICulture, which flows with the async context.
        CultureInfo.CurrentUICulture = culture;
        try
        {
            return localizer.GetAllStrings(includeParentCultures: false).ToList();
        }
        catch (MissingManifestResourceException)
        {
            // ResourceManagerStringLocalizer throws for a culture without its own resources.
            return null;
        }
        catch (MissingSatelliteAssemblyException)
        {
            return null;
        }
    }
}
