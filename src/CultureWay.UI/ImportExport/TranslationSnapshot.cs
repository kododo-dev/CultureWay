using Kododo.CultureWay.Core.Store;
using Kododo.CultureWay.Localization;

namespace Kododo.CultureWay.UI.ImportExport;

/// <summary>
/// The values the editor shows: the store's, falling back to the language's own read-only file
/// (for example <c>Foo.pl.resx</c>) for keys the store does not override.
/// </summary>
internal sealed class TranslationSnapshot
{
    private readonly Dictionary<(string Key, string Culture), string> _values;
    private readonly Dictionary<(string Key, string Culture), string> _defaults;

    private TranslationSnapshot(
        Dictionary<(string Key, string Culture), string> values,
        Dictionary<(string Key, string Culture), string> defaults)
    {
        _values = values;
        _defaults = defaults;
    }

    public static async Task<TranslationSnapshot> LoadAsync(
        IStore store,
        IEnumerable<IReadOnlySource> readOnlySources,
        CancellationToken cancellationToken)
    {
        var values = new Dictionary<(string Key, string Culture), string>(TranslationKeyComparer.Instance);

        foreach (var t in await store.GetAllAsync(cancellationToken))
            values[(t.Key, t.Culture)] = t.Value;

        // The files of parent cultures and the neutral file ("") bring their keys; a language only gets the value of its
        // own file, so a value it inherits counts as missing, as in the editor.
        var defaults = new Dictionary<(string Key, string Culture), string>(TranslationKeyComparer.Instance);
        foreach (var t in await FallbackCultures.ReadFilesAsync(readOnlySources, cancellationToken))
        {
            if (defaults.TryAdd((t.Key, t.Culture), t.Value))
                values.TryAdd((t.Key, t.Culture), t.Value);
        }

        return new TranslationSnapshot(values, defaults);
    }

    public IEnumerable<string> Keys => _values.Keys
        .Select(k => k.Key)
        .Distinct(StringComparer.Ordinal)
        .OrderBy(k => k, StringComparer.OrdinalIgnoreCase);

    public string? Get(string key, string culture) => _values.GetValueOrDefault((key, culture));

    /// <summary>The read-only default (for example from a .resx file), or <c>null</c> when no source has one.</summary>
    public string? GetDefault(string key, string culture) => _defaults.GetValueOrDefault((key, culture));

    /// <summary>
    /// Whether a key falls under a namespace as the editor's side menu selects it: <c>null</c> is
    /// every key, an empty string the keys without a namespace, and anything else that namespace
    /// and the ones nested in it.
    /// </summary>
    public static bool InNamespace(string key, string? ns)
    {
        if (ns is null)
            return true;

        // The same rule as the editor's extractNamespace.
        var lastDot = key.LastIndexOf('.');
        var keyNamespace = lastDot > 0 ? key[..lastDot] : "";
        if (ns.Length == 0)
            return keyNamespace.Length == 0;

        return keyNamespace == ns || keyNamespace.StartsWith(ns + ".", StringComparison.Ordinal);
    }
}
