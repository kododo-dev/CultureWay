using Kododo.CultureWay.Core.Model;
using Kododo.CultureWay.Core.Store;
using Kododo.CultureWay.Localization;
using Kododo.CultureWay.UI.DTO;
using Kododo.Reiho.AspNetCore.API;

namespace Kododo.CultureWay.UI.API.UpdateTranslations;

internal sealed class UpdateTranslationsHandler(
    IStore store,
    TranslationCache cache,
    CultureWayOptions options,
    EditorWriteLock writeLock,
    IEnumerable<IReadOnlySource> readOnlySources) : IRequestHandler<UpdateTranslations>
{
    public async Task HandleAsync(UpdateTranslations request, CancellationToken cancellationToken)
    {
        using var _ = await writeLock.EnterAsync(cancellationToken);

        var expected = request.Expected ?? [];
        var errors = Validate(request.Translations, request.KeysToDelete, expected);
        if (errors.Count > 0)
            throw new RequestException("The translations are not valid.") { Errors = errors };

        var stored = new Dictionary<(string Key, string Culture), string>(TranslationKeyComparer.Instance);
        foreach (var t in await store.GetAllAsync(cancellationToken))
            stored.TryAdd((t.Key, t.Culture), t.Value);

        var defaults = new Dictionary<(string Key, string Culture), string>(TranslationKeyComparer.Instance);
        foreach (var source in readOnlySources)
        {
            foreach (var t in await source.GetDefaultsAsync(cancellationToken))
                defaults.TryAdd((t.Key, t.Culture), t.Value);
        }

        // The editor shows the store's value, or else the read-only default, as GetTranslations returns them.
        string? Current(string key, string culture)
            => stored.TryGetValue((key, culture), out var value) || defaults.TryGetValue((key, culture), out value) ? value : null;

        var conflicts = expected
            .Where(e => !string.Equals(Current(e.Key, e.Culture.Trim()), e.Value, StringComparison.Ordinal))
            .Select(e => $"{e.Key} [{e.Culture}]")
            .ToArray();
        if (conflicts.Length > 0)
            throw RequestException.Conflict($"Someone else changed these translations in the meantime: {string.Join(", ", conflicts)}.");

        // Cultures as configured, so the cache and the store never hold two spellings of one culture.
        var keysToDelete = request.KeysToDelete
            .Select(k => (k.Key, Culture: options.FindCulture(k.Culture) ?? k.Culture))
            .ToList();
        var translations = new List<Translation>(request.Translations.Length);
        foreach (var t in request.Translations)
        {
            var culture = options.FindCulture(t.Culture)!;
            // A value equal to the read-only default is not stored, so the pair keeps following the source (.resx).
            if (defaults.TryGetValue((t.Key, culture), out var defaultValue) && string.Equals(defaultValue, t.Value, StringComparison.Ordinal))
            {
                if (stored.ContainsKey((t.Key, culture)))
                    keysToDelete.Add((t.Key, culture));
                continue;
            }
            translations.Add(new Translation(t.Key, culture, t.Value));
        }

        await store.SaveAsync(translations, keysToDelete.Distinct().ToArray(), cancellationToken);
        // The change is saved, so a cancelled request must not leave the cache without it.
        cache.Load(await store.GetAllAsync(CancellationToken.None));
    }

    /// <summary>Messages per field of the request, named as in its JSON (<c>translations[2].culture</c>).</summary>
    private Dictionary<string, string[]> Validate(TranslationDto[] translations, TranslationKeyDto[] keysToDelete, ExpectedValueDto[] expected)
    {
        var errors = new Dictionary<string, string[]>();
        for (var i = 0; i < translations.Length; i++)
        {
            var t = translations[i];
            if (string.IsNullOrWhiteSpace(t.Key))
                errors[$"translations[{i}].key"] = ["Translation key must not be empty."];
            else if (string.IsNullOrWhiteSpace(t.Culture))
                errors[$"translations[{i}].culture"] = [$"{t.Key}: culture must not be empty."];
            else if (options.FindCulture(t.Culture) is null)
                errors[$"translations[{i}].culture"] = [$"{t.Key}: culture '{t.Culture}' is not in SupportedCultures."];
            else if (t.Value is null)
                errors[$"translations[{i}].value"] = [$"{t.Key} [{t.Culture}]: value must not be null."];
        }

        for (var i = 0; i < keysToDelete.Length; i++)
        {
            var k = keysToDelete[i];
            if (string.IsNullOrWhiteSpace(k.Key))
                errors[$"keysToDelete[{i}].key"] = ["Delete key must not be empty."];
            else if (string.IsNullOrWhiteSpace(k.Culture))
                errors[$"keysToDelete[{i}].culture"] = [$"{k.Key}: culture to delete must not be empty."];
        }

        for (var i = 0; i < expected.Length; i++)
        {
            var e = expected[i];
            if (string.IsNullOrWhiteSpace(e.Key) || string.IsNullOrWhiteSpace(e.Culture))
                errors[$"expected[{i}]"] = ["Expected value needs a key and a culture."];
        }

        return errors;
    }
}
