using Kododo.CultureWay.Core.Model;

namespace Kododo.CultureWay.Core.Store;

/// <summary>
/// Defines the persistence contract for CultureWay translations.
/// Implement this interface to use a custom storage backend (e.g. a database, a file, Redis).
/// </summary>
public interface IStore
{
    /// <summary>
    /// Called once at startup by <c>InitializeCultureWayAsync</c>, before the translations are loaded.
    /// Use it to create the schema or warm up connections.
    /// </summary>
    Task InitializeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns all translations currently persisted in the store.
    /// </summary>
    Task<IReadOnlyList<Translation>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists the provided translations. Existing entries for the same
    /// (<see cref="Translation.Key"/>, <see cref="Translation.Culture"/>) pair are overwritten.
    /// </summary>
    Task SetAsync(IReadOnlyCollection<Translation> translations, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes translations for the specified (key, culture) pairs.
    /// Non-existent pairs are silently ignored.
    /// </summary>
    Task DeleteAsync(IReadOnlyCollection<(string Key, string Culture)> keys, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes <paramref name="keysToDelete"/> and then writes <paramref name="translations"/>, as one change.
    /// The default implementation calls <see cref="DeleteAsync"/> and <see cref="SetAsync"/>. Override it to do both
    /// in one transaction.
    /// </summary>
    async Task SaveAsync(
        IReadOnlyCollection<Translation> translations,
        IReadOnlyCollection<(string Key, string Culture)> keysToDelete,
        CancellationToken cancellationToken = default)
    {
        if (keysToDelete.Count > 0)
            await DeleteAsync(keysToDelete, cancellationToken);
        if (translations.Count > 0)
            await SetAsync(translations, cancellationToken);
    }

    /// <summary>
    /// Returns culture codes that were added at runtime through the translation editor,
    /// in addition to the cultures configured via <c>CultureWayOptions.SupportedCultures</c>.
    /// The default implementation returns an empty list. Override it so cultures added at runtime
    /// survive a restart.
    /// </summary>
    Task<IReadOnlyList<string>> GetSupportedCulturesAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>([]);

    /// <summary>
    /// Persists a culture code added at runtime through the translation editor so it can be
    /// restored by <see cref="GetSupportedCulturesAsync"/> after a restart. A store that remembers removed
    /// cultures also forgets the removal of this code, so <see cref="GetRemovedCulturesAsync"/> no longer returns it.
    /// The default implementation is a no-op.
    /// </summary>
    Task AddSupportedCultureAsync(string culture, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    /// <summary>
    /// Removes a culture and its translations. Transactional stores should override this operation.
    /// </summary>
    async Task DeleteCultureAsync(string culture, CancellationToken cancellationToken = default)
    {
        var rows = (await GetAllAsync(cancellationToken))
            .Where(t => string.Equals(t.Culture, culture, StringComparison.OrdinalIgnoreCase)).ToArray();
        try
        {
            if (rows.Length > 0)
                await DeleteAsync(rows.Select(t => (t.Key, t.Culture)).ToArray(), cancellationToken);
            await RemoveSupportedCultureAsync(culture, cancellationToken);
        }
        catch
        {
            // Best effort for stores without transactions, even if the request was cancelled.
            if (rows.Length > 0) await SetAsync(rows, CancellationToken.None);
            throw;
        }
    }

    /// <summary>
    /// Removes a culture code deleted through the translation editor, so it is no longer returned by
    /// <see cref="GetSupportedCulturesAsync"/>, and remembers it for <see cref="GetRemovedCulturesAsync"/>, so a culture
    /// from the startup configuration stays deleted after a restart.
    /// Non-existent codes are silently ignored. The default implementation is a no-op.
    /// </summary>
    Task RemoveSupportedCultureAsync(string culture, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    /// <summary>
    /// Returns culture codes deleted at runtime through the translation editor and not added again.
    /// <c>InitializeCultureWayAsync</c> leaves them out of <c>CultureWayOptions.SupportedCultures</c>, except the
    /// default culture. The default implementation returns an empty list, so a deleted culture that is in the startup
    /// configuration comes back after a restart; override it together with <see cref="RemoveSupportedCultureAsync"/>.
    /// </summary>
    Task<IReadOnlyList<string>> GetRemovedCulturesAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>([]);

    /// <summary>
    /// Returns the default culture code persisted at runtime through the translation editor,
    /// or <c>null</c> if none has been set, in which case <c>CultureWayOptions.DefaultCulture</c>
    /// from startup configuration applies. The default implementation returns <c>null</c>.
    /// </summary>
    Task<string?> GetDefaultCultureAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<string?>(null);

    /// <summary>
    /// Persists the default culture code selected at runtime through the translation editor so it
    /// can be restored by <see cref="GetDefaultCultureAsync"/> after a restart.
    /// The default implementation is a no-op.
    /// </summary>
    Task SetDefaultCultureAsync(string culture, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
