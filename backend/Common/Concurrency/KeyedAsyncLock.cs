namespace tesis.Backend.Common.Concurrency;

/// <summary>
/// Exclusión mutua asíncrona por clave. Sirve para que varias peticiones idénticas y simultáneas
/// (por ejemplo, la búsqueda de facturas y el dashboard sobre el mismo rango) no repitan el mismo
/// trabajo costoso: la primera lo calcula, las demás esperan y encuentran el resultado en caché.
/// Cada espera respeta el <see cref="CancellationToken"/> de quien espera, y la entrada de una clave
/// se elimina cuando nadie la usa, para no acumular memoria.
/// </summary>
public sealed class KeyedAsyncLock
{
    private sealed class Entry
    {
        public readonly SemaphoreSlim Semaphore = new(1, 1);
        public int References;
    }

    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    /// <summary>Espera el turno de <paramref name="key"/>; liberar con <c>Dispose</c> del valor devuelto.</summary>
    public async Task<IDisposable> AcquireAsync(string key, CancellationToken cancellationToken = default)
    {
        Entry entry;
        lock (_entries)
        {
            if (!_entries.TryGetValue(key, out entry!))
            {
                entry = new Entry();
                _entries[key] = entry;
            }

            entry.References++;
        }

        try
        {
            await entry.Semaphore.WaitAsync(cancellationToken);
        }
        catch
        {
            ReleaseReference(key, entry);
            throw;
        }

        return new Releaser(this, key, entry);
    }

    private void ReleaseReference(string key, Entry entry)
    {
        lock (_entries)
        {
            if (--entry.References == 0)
            {
                _entries.Remove(key);
            }
        }
    }

    private sealed class Releaser(KeyedAsyncLock owner, string key, Entry entry) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 1)
            {
                return;
            }

            entry.Semaphore.Release();
            owner.ReleaseReference(key, entry);
        }
    }
}
