namespace Kododo.CultureWay.UI;

/// <summary>
/// Runs the editor's writes one at a time, so the supported cultures in memory, the store and the cache are changed
/// together and two requests cannot overwrite each other's change.
/// </summary>
internal sealed class EditorWriteLock
{
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    public async Task<IDisposable> EnterAsync(CancellationToken cancellationToken)
    {
        await _semaphore.WaitAsync(cancellationToken);
        return new Release(_semaphore);
    }

    private sealed class Release(SemaphoreSlim semaphore) : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
                semaphore.Release();
        }
    }
}
