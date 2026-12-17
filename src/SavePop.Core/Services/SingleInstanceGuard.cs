namespace SavePop.Core.Services;

public sealed class SingleInstanceGuard : IDisposable
{
    private readonly string _mutexName;
    private Mutex? _mutex;
    private bool _ownsMutex;
    private bool _disposed;

    public SingleInstanceGuard(string mutexName = @"Local\SavePop_SingleInstance_Mutex_v1")
    {
        _mutexName = mutexName;
    }

    public bool TryAcquire()
    {
        if (_disposed)
        {
            return false;
        }

        if (_ownsMutex)
        {
            return true;
        }

        _mutex = new Mutex(initiallyOwned: true, name: _mutexName, out bool createdNew);
        if (createdNew)
        {
            _ownsMutex = true;
            return true;
        }

        // Another instance already created this mutex. Only recover if it was abandoned by a crashed process.
        try
        {
            bool acquired = _mutex.WaitOne(0, exitContext: false);
            if (acquired)
            {
                // Release immediately: either re-entrant on same thread or unlocked but still alive
                _mutex.ReleaseMutex();
            }

            _mutex.Dispose();
            _mutex = null;
            return false;
        }
        catch (AbandonedMutexException)
        {
            _ownsMutex = true;
            return true;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_mutex is not null)
        {
            if (_ownsMutex)
            {
                try
                {
                    _mutex.ReleaseMutex();
                }
                catch
                {
                    // Ignore if already released
                }

                _ownsMutex = false;
            }

            _mutex.Dispose();
            _mutex = null;
        }
    }
}
