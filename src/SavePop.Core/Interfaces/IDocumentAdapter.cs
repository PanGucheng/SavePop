using SavePop.Core.Models;

namespace SavePop.Core.Interfaces;

public interface IDocumentAdapter
{
    OfficeAppKind AppKind { get; }

    bool CanHandleWindow(nint topLevelHwnd, string windowClassName);

    /// <summary>
    /// Queries the foreground document for the specified top-level window.
    /// Must be invoked on an STA thread.
    /// </summary>
    DocumentQueryResult TryQueryDocument(nint topLevelHwnd);
}

public interface IDocumentQueryService : IDisposable
{
    bool IsSupportedWindow(nint topLevelHwnd);

    bool IsOwnedDialogOrRelatedWindow(nint candidateHwnd, nint trackedTopLevelHwnd);

    bool IsWindowAlive(nint hwnd);

    nint GetForegroundWindowHandle();

    Task<DocumentQueryResult> QueryDocumentAsync(nint topLevelHwnd, CancellationToken cancellationToken = default);
}

public interface IFileClipboardService
{
    ClipboardCopyResult CopyFileToClipboard(string filePath);
}
