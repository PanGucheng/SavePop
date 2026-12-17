using SavePop.Adapters.Com;
using SavePop.Adapters.Native;
using SavePop.Core.Interfaces;
using SavePop.Core.Models;

namespace SavePop.Adapters.Office;

public sealed class OfficeDocumentQueryService : IDocumentQueryService
{
    private readonly IReadOnlyList<IDocumentAdapter> _adapters;
    private readonly StaComDispatcher _dispatcher;
    private bool _disposed;

    public OfficeDocumentQueryService(IEnumerable<IDocumentAdapter> adapters, StaComDispatcher? dispatcher = null)
    {
        _adapters = adapters.ToList();
        _dispatcher = dispatcher ?? new StaComDispatcher();
    }

    public bool IsSupportedWindow(nint topLevelHwnd)
    {
        if (!Win32WindowHelper.IsWindowAlive(topLevelHwnd))
        {
            return false;
        }

        nint root = Win32WindowHelper.GetRootWindow(topLevelHwnd);
        string className = Win32WindowHelper.GetWindowClassName(root);
        return FindAdapter(root, className) is not null;
    }

    public bool IsOwnedDialogOrRelatedWindow(nint candidateHwnd, nint trackedTopLevelHwnd)
    {
        return Win32WindowHelper.IsOwnedDialogOrRelatedWindow(candidateHwnd, trackedTopLevelHwnd);
    }

    public bool IsWindowAlive(nint hwnd) => Win32WindowHelper.IsWindowAlive(hwnd);

    public nint GetForegroundWindowHandle()
    {
        nint fg = Win32WindowHelper.GetForegroundWindowHandle();
        return fg == 0 ? 0 : Win32WindowHelper.GetRootWindow(fg);
    }

    public Task<DocumentQueryResult> QueryDocumentAsync(nint topLevelHwnd, CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            return Task.FromResult(DocumentQueryResult.Error("查询服务已释放"));
        }

        if (!Win32WindowHelper.IsWindowAlive(topLevelHwnd))
        {
            return Task.FromResult(DocumentQueryResult.NoDocument("目标窗口已关闭"));
        }

        nint root = Win32WindowHelper.GetRootWindow(topLevelHwnd);
        string className = Win32WindowHelper.GetWindowClassName(root);
        IDocumentAdapter? adapter = FindAdapter(root, className);
        if (adapter is null)
        {
            return Task.FromResult(DocumentQueryResult.Unsupported());
        }

        return _dispatcher.InvokeAsync(() => adapter.TryQueryDocument(root), cancellationToken);
    }

    private IDocumentAdapter? FindAdapter(nint rootHwnd, string className)
    {
        foreach (IDocumentAdapter adapter in _adapters)
        {
            if (adapter.CanHandleWindow(rootHwnd, className))
            {
                return adapter;
            }
        }

        return null;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _dispatcher.Dispose();
    }
}
