using Kododo.CultureWay.Core.Store;
using Kododo.CultureWay.Localization;

namespace Kododo.CultureWay.UI;

/// <summary>
/// Runs a change to the translations made outside the editor (for example an undo in the host application) as one of
/// the editor's writes: never at the same time as a save, an import or a language change in the editor, and with the
/// cache of <c>IStringLocalizer</c> read again from the store afterwards. Registered by <c>AddEditor</c>.
/// </summary>
public sealed class EditorWriter
{
    private readonly IStore _store;
    private readonly TranslationCache _cache;
    private readonly EditorWriteLock _writeLock;

    internal EditorWriter(IStore store, TranslationCache cache, EditorWriteLock writeLock)
    {
        _store = store;
        _cache = cache;
        _writeLock = writeLock;
    }

    /// <summary>
    /// Runs <paramref name="write"/> with the store while no editor write runs. The cache is read again from the
    /// store afterwards, also when <paramref name="write"/> throws, since it may have written part of its change.
    /// </summary>
    /// <returns>What <paramref name="write"/> returns.</returns>
    public async Task<T> WriteAsync<T>(Func<IStore, CancellationToken, Task<T>> write, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(write);

        using var _ = await _writeLock.EnterAsync(cancellationToken);
        try
        {
            return await write(_store, cancellationToken);
        }
        finally
        {
            _cache.Load(await _store.GetAllAsync(CancellationToken.None));
        }
    }
}
