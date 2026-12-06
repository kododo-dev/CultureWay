using Kododo.CultureWay.Core.Model;
using Kododo.CultureWay.Core.Store;
using Kododo.CultureWay.Localization;
using Kododo.CultureWay.UI.DTO;
using Kododo.Reiho.AspNetCore.API;

namespace Kododo.CultureWay.UI.API.GetTranslations;

internal sealed class GetTranslationsHandler(
    IStore store,
    IEnumerable<IReadOnlySource> readOnlySources,
    CultureWayOptions options) : IRequestHandler<GetTranslations, TranslationDto[]>
{
    public async Task<TranslationDto[]> HandleAsync(GetTranslations request, CancellationToken cancellationToken)
    {
        var storeTranslations = await store.GetAllAsync(cancellationToken);

        // A store may hold one pair in two spellings of the culture (pl-pl and pl-PL); the first one wins, as in the cache.
        var storeMap = new Dictionary<(string Key, string Culture), Translation>(TranslationKeyComparer.Instance);
        foreach (var t in storeTranslations)
        {
            // The culture as configured (pl-PL, not the store's pl-pl), as the editor looks its cells up by that spelling.
            var culture = Normalize(t.Culture);
            storeMap.TryAdd((t.Key, culture), t with { Culture = culture });
        }

        // The read-only files by their culture: the supported cultures' own files, their parents' and the neutral one ("").
        var files = new Dictionary<(string Key, string Culture), string>(TranslationKeyComparer.Instance);
        foreach (var t in await FallbackCultures.ReadFilesAsync(readOnlySources, cancellationToken))
            files.TryAdd((t.Key, Normalize(t.Culture)), t.Value);

        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (key, _) in storeMap.Keys) keys.Add(key);
        foreach (var (key, _) in files.Keys) keys.Add(key);

        var result = new List<TranslationDto>();

        // Values of languages that are no longer supported stay in the list, as the store has them.
        foreach (var t in storeMap.Values)
        {
            if (options.FindCulture(t.Culture) is null)
                result.Add(new TranslationDto(t.Key, t.Culture, t.Value));
        }

        foreach (var key in keys)
        {
            foreach (var culture in options.SupportedCultures.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var hasOwnDefault = files.TryGetValue((key, culture), out var ownDefault);
                var inherited = Inherited(key, culture, storeMap, files);

                if (storeMap.TryGetValue((key, culture), out var stored))
                    result.Add(new TranslationDto(key, culture, stored.Value, hasOwnDefault, ownDefault, inherited?.Value, inherited?.From));
                else if (hasOwnDefault)
                    result.Add(new TranslationDto(key, culture, ownDefault!, true, ownDefault, inherited?.Value, inherited?.From));
                else if (inherited is not null)
                    result.Add(new TranslationDto(key, culture, "", InheritedValue: inherited.Value.Value, InheritedFrom: inherited.Value.From, IsInherited: true));
            }
        }

        return result
            .OrderBy(t => t.Key, StringComparer.OrdinalIgnoreCase)
            .ThenBy(t => t.Culture, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>
    /// What the localizer shows for the pair without a value of its own: the value of the nearest parent culture, from the
    /// store or else its file, or else the neutral file. The default culture is left out, so a pair counts as missing
    /// until something in its own chain has it.
    /// </summary>
    private (string Value, string From)? Inherited(
        string key,
        string culture,
        Dictionary<(string Key, string Culture), Translation> storeMap,
        Dictionary<(string Key, string Culture), string> files)
    {
        foreach (var parent in FallbackCultures.Inherited(culture))
        {
            if (storeMap.TryGetValue((key, parent), out var stored))
                return (stored.Value, Normalize(parent));
            if (files.TryGetValue((key, parent), out var value))
                return (value, Normalize(parent));
        }
        return null;
    }

    private string Normalize(string culture) => options.FindCulture(culture) ?? culture;
}
