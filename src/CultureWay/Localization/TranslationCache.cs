using System.Diagnostics.CodeAnalysis;
using Kododo.CultureWay.Core.Model;
using Kododo.CultureWay.Core.Store;

namespace Kododo.CultureWay.Localization;

/// <summary>
/// The store's translations and the files of the read-only sources (such as .resx files). The files are kept by the
/// culture of the file, including parent cultures and the neutral file (culture <c>""</c>), and the store's value of
/// a pair comes before the file of the same culture.
/// </summary>
internal sealed class TranslationCache
{
    private volatile IReadOnlyDictionary<(string Key, string Culture), string> _data = Empty();
    private volatile IReadOnlyDictionary<(string Key, string Culture), string> _defaults = Empty();

    internal void Load(IEnumerable<Translation> translations) => _data = ToDictionary(translations);

    internal void LoadDefaults(IEnumerable<Translation> defaults) => _defaults = ToDictionary(defaults);

    /// <summary>Reads the files of every source again, e.g. after a culture was added.</summary>
    internal async Task LoadDefaultsAsync(IEnumerable<IReadOnlySource> sources, CancellationToken cancellationToken)
        => LoadDefaults(await FallbackCultures.ReadFilesAsync(sources, cancellationToken));

    /// <summary>The store's value of the pair, or else the value of the file of that culture.</summary>
    internal bool TryGetValue(string key, string culture, [NotNullWhen(true)] out string? value)
        => _data.TryGetValue((key, culture), out value) || _defaults.TryGetValue((key, culture), out value);

    internal IReadOnlyCollection<Translation> GetAll()
    {
        var data = _data;
        return data
            .Concat(_defaults.Where(kv => !data.ContainsKey(kv.Key)))
            .Select(kv => new Translation(kv.Key.Key, kv.Key.Culture, kv.Value))
            .ToList();
    }

    private static Dictionary<(string Key, string Culture), string> Empty() => new(TranslationKeyComparer.Instance);

    // The first value wins, as with several read-only sources in the editor.
    private static Dictionary<(string Key, string Culture), string> ToDictionary(IEnumerable<Translation> translations)
    {
        var result = Empty();
        foreach (var t in translations)
            result.TryAdd((t.Key, t.Culture), t.Value);
        return result;
    }
}
