using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace SavePop.Adapters.Com;

/// <summary>
/// Runs all COM / AccessibleObjectFromWindow operations on a dedicated STA thread
/// with a proper Win32 message pump and zero idle CPU usage.
/// </summary>
public sealed class StaComDispatcher : IDisposable
{
    private const uint QS_ALLINPUT = 0x04FF;
    private const uint WAIT_OBJECT_0 = 0x00000000;
    private const uint INFINITE = 0xFFFFFFFF;
    private const uint PM_REMOVE = 0x0001;

    private readonly ConcurrentQueue<Action> _queue = new();
    private readonly AutoResetEvent _workAvailable = new(false);
    private readonly CancellationTokenSource _shutdownCts = new();
    private readonly Thread _thread;
    private volatile bool _disposed;

    public StaComDispatcher(string threadName = "SavePop.StaComWorker")
    {
        _thread = new Thread(ThreadLoop)
        {
            IsBackground = true,
            Name = threadName
        };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    public Task<T> InvokeAsync<T>(Func<T> func, CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            return Task.FromException<T>(new ObjectDisposedException(nameof(StaComDispatcher)));
        }

        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);

        if (cancellationToken.IsCancellationRequested)
        {
            tcs.TrySetCanceled(cancellationToken);
            return tcs.Task;
        }

        CancellationTokenRegistration reg = default;
        if (cancellationToken.CanBeCanceled)
        {
            reg = cancellationToken.Register(() => tcs.TrySetCanceled(cancellationToken));
        }

        _queue.Enqueue(() =>
        {
            using (reg)
            {
                if (cancellationToken.IsCancellationRequested || tcs.Task.IsCanceled)
                {
                    tcs.TrySetCanceled(cancellationToken);
                    return;
                }

                try
                {
                    T result = func();
                    tcs.TrySetResult(result);
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                }
            }
        });

        try
        {
            _workAvailable.Set();
        }
        catch (ObjectDisposedException)
        {
            tcs.TrySetException(new ObjectDisposedException(nameof(StaComDispatcher)));
        }

        return tcs.Task;
    }

    private void ThreadLoop()
    {
        nint waitHandle = _workAvailable.SafeWaitHandle.DangerousGetHandle();
        nint[] handles = [waitHandle];

        while (!_shutdownCts.IsCancellationRequested)
        {
            DrainQueue();
            PumpPendingMessages();

            if (_shutdownCts.IsCancellationRequested)
            {
                break;
            }

            uint waitResult = MsgWaitForMultipleObjectsEx(
                1,
                handles,
                INFINITE,
                QS_ALLINPUT,
                0);

            if (waitResult == WAIT_OBJECT_0 + 1)
            {
                PumpPendingMessages();
            }
        }

        DrainQueue();
        // Flush any remaining RCWs on shutdown
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    private void DrainQueue()
    {
        while (_queue.TryDequeue(out Action? action))
        {
            try
            {
                action();
            }
            catch
            {
                // Handled inside TCS wrapper
            }
        }
    }

    private static void PumpPendingMessages()
    {
        while (PeekMessageW(out MSG msg, 0, 0, 0, PM_REMOVE))
        {
            TranslateMessage(ref msg);
            DispatchMessageW(ref msg);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _shutdownCts.Cancel();

        try
        {
            _workAvailable.Set();
        }
        catch
        {
            // Ignore
        }

        if (Thread.CurrentThread != _thread && _thread.IsAlive)
        {
            _thread.Join(TimeSpan.FromSeconds(2));
        }

        _workAvailable.Dispose();
        _shutdownCts.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public nint hwnd;
        public uint message;
        public nuint wParam;
        public nint lParam;
        public uint time;
        public int ptX;
        public int ptY;
    }

    [DllImport("user32.dll")]
    private static extern uint MsgWaitForMultipleObjectsEx(
        uint nCount,
        nint[] pHandles,
        uint dwMilliseconds,
        uint dwWakeMask,
        uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool PeekMessageW(out MSG lpMsg, nint hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern nint DispatchMessageW(ref MSG lpMsg);
}
