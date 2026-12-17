using SavePop.Core.Interfaces;
using SavePop.Core.Models;

namespace SavePop.Core.Services;

public sealed record PopupTarget(
    long RequestId,
    OfficeAppKind AppKind,
    nint TopLevelWindowHandle,
    string DocumentIdentity,
    string FilePath,
    string FileName,
    DateTimeOffset ConfirmedAtUtc);

public enum PopupDismissReason
{
    EscapePressed = 0,
    TypingActivity = 1,
    ForegroundChanged = 2,
    WindowClosed = 3,
    Disabled = 4,
    Superseded = 5
}

public sealed record SaveMonitorOptions
{
    public TimeSpan NormalSaveTimeout { get; init; } = TimeSpan.FromSeconds(10);
    public TimeSpan FirstSaveTimeout { get; init; } = TimeSpan.FromSeconds(120);
    public TimeSpan StabilizationDelay { get; init; } = TimeSpan.FromMilliseconds(60);
    public TimeSpan NormalPollInterval { get; init; } = TimeSpan.FromMilliseconds(50);
    public TimeSpan FirstSavePollInterval { get; init; } = TimeSpan.FromMilliseconds(100);
    public TimeSpan InitialComBusyGrace { get; init; } = TimeSpan.FromMilliseconds(500);
    public TimeSpan FirstSaveCancelGrace { get; init; } = TimeSpan.FromMilliseconds(600);
}

public sealed class SaveMonitorCoordinator : IDisposable
{
    private readonly IDocumentQueryService _queryService;
    private readonly IFileClipboardService _clipboardService;
    private readonly Func<string?, LocalFileCheckResult> _fileReadabilityChecker;
    private readonly SaveMonitorOptions _options;

    private readonly object _stateLock = new();
    private long _currentRequestId;
    private ActiveSession? _activeSession;
    private PopupTarget? _visiblePopupTarget;
    private bool _isEnabled = true;
    private bool _disposed;

    public SaveMonitorCoordinator(
        IDocumentQueryService queryService,
        IFileClipboardService clipboardService,
        SaveMonitorOptions? options = null,
        Func<string?, LocalFileCheckResult>? fileReadabilityChecker = null)
    {
        _queryService = queryService;
        _clipboardService = clipboardService;
        _options = options ?? new SaveMonitorOptions();
        _fileReadabilityChecker = fileReadabilityChecker ?? LocalPathValidator.CheckFileReadable;
    }

    public event Action<PopupTarget>? PopupReady;
    public event Action<PopupDismissReason>? PopupDismissRequested;

    public bool IsEnabled
    {
        get
        {
            lock (_stateLock)
            {
                return _isEnabled;
            }
        }
        set
        {
            bool shouldDismiss = false;
            lock (_stateLock)
            {
                if (_isEnabled == value)
                {
                    return;
                }

                _isEnabled = value;
                if (!_isEnabled)
                {
                    CancelActiveSessionLocked();
                    if (_visiblePopupTarget is not null)
                    {
                        _visiblePopupTarget = null;
                        shouldDismiss = true;
                    }
                }
            }

            if (shouldDismiss)
            {
                PopupDismissRequested?.Invoke(PopupDismissReason.Disabled);
            }
        }
    }

    public PopupTarget? CurrentPopupTarget
    {
        get
        {
            lock (_stateLock)
            {
                return _visiblePopupTarget;
            }
        }
    }

    public void NotifyPopupHidden()
    {
        lock (_stateLock)
        {
            _visiblePopupTarget = null;
        }
    }

    public void OnSaveShortcutPressed(nint foregroundTopLevelHwnd)
    {
        if (_disposed || foregroundTopLevelHwnd == 0)
        {
            return;
        }

        if (!IsEnabled || !_queryService.IsSupportedWindow(foregroundTopLevelHwnd))
        {
            return;
        }

        ActiveSession newSession;
        lock (_stateLock)
        {
            if (!_isEnabled || _disposed)
            {
                return;
            }

            CancelActiveSessionLocked();
            long requestId = ++_currentRequestId;
            newSession = new ActiveSession(requestId, foregroundTopLevelHwnd);
            _activeSession = newSession;
        }

        _ = Task.Run(() => RunMonitorSessionAsync(newSession));
    }

    public void OnForegroundWindowChanged(nint newForegroundRootHwnd)
    {
        if (_disposed)
        {
            return;
        }

        bool dismissPopup = false;
        lock (_stateLock)
        {
            if (_visiblePopupTarget is not null &&
                newForegroundRootHwnd != _visiblePopupTarget.TopLevelWindowHandle)
            {
                _visiblePopupTarget = null;
                dismissPopup = true;
            }

            if (_activeSession is not null)
            {
                bool related = newForegroundRootHwnd != 0 &&
                               _queryService.IsOwnedDialogOrRelatedWindow(newForegroundRootHwnd, _activeSession.TopLevelHwnd);
                if (!related)
                {
                    CancelActiveSessionLocked();
                }
                else if (newForegroundRootHwnd != _activeSession.TopLevelHwnd)
                {
                    _activeSession.SawRelatedDialog = true;
                }
            }
        }

        if (dismissPopup)
        {
            PopupDismissRequested?.Invoke(PopupDismissReason.ForegroundChanged);
        }
    }

    public void OnWindowClosedOrMinimized(nint hwnd)
    {
        if (_disposed || hwnd == 0)
        {
            return;
        }

        bool dismissPopup = false;
        lock (_stateLock)
        {
            if (_visiblePopupTarget is not null && _visiblePopupTarget.TopLevelWindowHandle == hwnd)
            {
                _visiblePopupTarget = null;
                dismissPopup = true;
            }

            if (_activeSession is not null && _activeSession.TopLevelHwnd == hwnd)
            {
                CancelActiveSessionLocked();
            }
        }

        if (dismissPopup)
        {
            PopupDismissRequested?.Invoke(PopupDismissReason.WindowClosed);
        }
    }

    public void OnEscapePressed()
    {
        DismissVisiblePopup(PopupDismissReason.EscapePressed);
    }

    public void OnTypingActivityDetected()
    {
        // Only dismiss an already-visible popup; never cancel an in-progress Save As monitor
        DismissVisiblePopup(PopupDismissReason.TypingActivity);
    }

    public async Task<ClipboardCopyResult> ExecuteCopyAsync(PopupTarget target, CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            return new ClipboardCopyResult(ClipboardCopyStatus.Error, "服务已停止");
        }

        lock (_stateLock)
        {
            if (target.RequestId != _currentRequestId)
            {
                return new ClipboardCopyResult(ClipboardCopyStatus.Error, "文档状态已失效");
            }
        }

        if (!_queryService.IsWindowAlive(target.TopLevelWindowHandle))
        {
            return new ClipboardCopyResult(ClipboardCopyStatus.Error, "原窗口已关闭");
        }

        DocumentQueryResult freshResult;
        try
        {
            freshResult = await _queryService.QueryDocumentAsync(target.TopLevelWindowHandle, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return new ClipboardCopyResult(ClipboardCopyStatus.Error, "操作已取消");
        }

        if (freshResult.Status != DocumentQueryStatus.Ok || freshResult.Snapshot is null)
        {
            return new ClipboardCopyResult(ClipboardCopyStatus.Error, "无法确认文档状态");
        }

        DocumentSnapshot fresh = freshResult.Snapshot;

        if (!fresh.IsLocalFile ||
            !LocalPathValidator.PathsEqual(fresh.FullName, target.FilePath) ||
            !string.Equals(fresh.DocumentIdentity, target.DocumentIdentity, StringComparison.Ordinal))
        {
            return new ClipboardCopyResult(ClipboardCopyStatus.Error, "文档已切换");
        }

        if (!fresh.IsSaved || fresh.IsBackgroundSaving)
        {
            return new ClipboardCopyResult(ClipboardCopyStatus.Error, "文档尚未保存");
        }

        LocalFileCheckResult fileCheck = _fileReadabilityChecker(fresh.FullName);
        if (fileCheck.Status == LocalFileCheckStatus.NotFound)
        {
            return new ClipboardCopyResult(ClipboardCopyStatus.FileNotFound, "文件已丢失");
        }

        if (!fileCheck.IsReadable)
        {
            return new ClipboardCopyResult(ClipboardCopyStatus.FileUnreadable, "文件不可读");
        }

        return _clipboardService.CopyFileToClipboard(fresh.FullName);
    }

    private async Task RunMonitorSessionAsync(ActiveSession session)
    {
        CancellationToken ct = session.Cts.Token;
        try
        {
            DocumentSnapshot? initial = await AcquireInitialSnapshotAsync(session, ct);
            if (ct.IsCancellationRequested || !IsCurrentSession(session))
            {
                return;
            }

            if (initial is null)
            {
                // COM remained busy right from t=0 (e.g., Save As dialog popped immediately);
                // treat as first-time save monitoring.
                await MonitorFirstSaveAsync(session, ct);
                return;
            }

            if (initial.IsLocalFile && initial.IsSaved && !initial.IsBackgroundSaving)
            {
                await MonitorAlreadySavedAsync(session, initial, ct);
            }
            else if (initial.IsLocalFile)
            {
                await MonitorNormalSaveAsync(session, initial, ct);
            }
            else
            {
                await MonitorFirstSaveAsync(session, ct);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on supersede/switch/close
        }
        catch
        {
            // Never crash background monitor task
        }
        finally
        {
            lock (_stateLock)
            {
                if (ReferenceEquals(_activeSession, session))
                {
                    _activeSession = null;
                }
            }
        }
    }

    private async Task<DocumentSnapshot?> AcquireInitialSnapshotAsync(ActiveSession session, CancellationToken ct)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow + _options.InitialComBusyGrace;

        while (!ct.IsCancellationRequested && IsCurrentSession(session))
        {
            if (!_queryService.IsWindowAlive(session.TopLevelHwnd))
            {
                return null;
            }

            DocumentQueryResult result = await _queryService.QueryDocumentAsync(session.TopLevelHwnd, ct);
            if (result.Status == DocumentQueryStatus.Ok && result.Snapshot is not null)
            {
                return result.Snapshot;
            }

            if (result.Status is DocumentQueryStatus.UnsupportedWindow or DocumentQueryStatus.NoDocument)
            {
                session.Cts.Cancel();
                return null;
            }

            if (result.Status == DocumentQueryStatus.ComBusy)
            {
                session.SawRelatedDialog = true;
            }

            if (DateTimeOffset.UtcNow >= deadline)
            {
                // Still busy -> return null so caller enters FirstSave monitor if COM busy,
                // or abort if hard error.
                if (result.Status != DocumentQueryStatus.ComBusy)
                {
                    session.Cts.Cancel();
                }

                return null;
            }

            await Task.Delay(_options.NormalPollInterval, ct);
        }

        return null;
    }

    private async Task MonitorAlreadySavedAsync(ActiveSession session, DocumentSnapshot initial, CancellationToken ct)
    {
        // Brief stabilization check to verify Office did not open a dialog or begin a save
        if (_options.StabilizationDelay > TimeSpan.Zero)
        {
            await Task.Delay(_options.StabilizationDelay, ct);
        }

        if (ct.IsCancellationRequested || !IsCurrentSession(session))
        {
            return;
        }

        if (!IsForegroundStillTarget(session.TopLevelHwnd))
        {
            return;
        }

        DocumentQueryResult recheck = await _queryService.QueryDocumentAsync(session.TopLevelHwnd, ct);
        if (recheck.Status != DocumentQueryStatus.Ok || recheck.Snapshot is null)
        {
            if (recheck.Status == DocumentQueryStatus.ComBusy)
            {
                // A save actually kicked off right after our initial snapshot
                await MonitorNormalSaveAsync(session, initial, ct);
            }

            return;
        }

        DocumentSnapshot snap = recheck.Snapshot;
        if (!snap.IsLocalFile || !string.Equals(snap.DocumentIdentity, initial.DocumentIdentity, StringComparison.Ordinal))
        {
            return;
        }

        if (!snap.IsSaved || snap.IsBackgroundSaving)
        {
            await MonitorNormalSaveAsync(session, snap, ct);
            return;
        }

        if (!_fileReadabilityChecker(snap.FullName).IsReadable)
        {
            await MonitorNormalSaveAsync(session, snap, ct);
            return;
        }

        PublishPopupReady(session, snap);
    }

    private async Task MonitorNormalSaveAsync(ActiveSession session, DocumentSnapshot initial, CancellationToken ct)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow + _options.NormalSaveTimeout;

        while (!ct.IsCancellationRequested && IsCurrentSession(session) && DateTimeOffset.UtcNow <= deadline)
        {
            if (!_queryService.IsWindowAlive(session.TopLevelHwnd))
            {
                return;
            }

            nint fg = _queryService.GetForegroundWindowHandle();
            if (fg != 0 && !_queryService.IsOwnedDialogOrRelatedWindow(fg, session.TopLevelHwnd))
            {
                return;
            }

            DocumentQueryResult result = await _queryService.QueryDocumentAsync(session.TopLevelHwnd, ct);
            if (result.Status == DocumentQueryStatus.ComBusy)
            {
                session.SawRelatedDialog = true;
            }
            else if (result.Status == DocumentQueryStatus.Ok && result.Snapshot is not null)
            {
                DocumentSnapshot snap = result.Snapshot;

                // Ensure document identity did not unexpectedly switch (except ReadOnly -> Save As new file)
                bool identityOk = string.Equals(snap.DocumentIdentity, initial.DocumentIdentity, StringComparison.Ordinal) ||
                                  (initial.IsReadOnly && snap.IsLocalFile && snap.IsSaved);

                if (!identityOk)
                {
                    return;
                }

                if (snap.IsLocalFile && snap.IsSaved && !snap.IsBackgroundSaving)
                {
                    if (fg == 0 || fg == session.TopLevelHwnd)
                    {
                        if (_fileReadabilityChecker(snap.FullName).IsReadable)
                        {
                            PublishPopupReady(session, snap);
                            return;
                        }
                    }
                }
            }
            else if (result.Status is DocumentQueryStatus.UnsupportedWindow or DocumentQueryStatus.NoDocument)
            {
                return;
            }

            await Task.Delay(_options.NormalPollInterval, ct);
        }
    }

    private async Task MonitorFirstSaveAsync(ActiveSession session, CancellationToken ct)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow + _options.FirstSaveTimeout;
        DateTimeOffset? returnedUnsavedSince = null;

        while (!ct.IsCancellationRequested && IsCurrentSession(session) && DateTimeOffset.UtcNow <= deadline)
        {
            if (!_queryService.IsWindowAlive(session.TopLevelHwnd))
            {
                return;
            }

            nint fg = _queryService.GetForegroundWindowHandle();
            if (fg != 0)
            {
                if (!_queryService.IsOwnedDialogOrRelatedWindow(fg, session.TopLevelHwnd))
                {
                    // User switched to another document or application
                    return;
                }

                if (fg != session.TopLevelHwnd)
                {
                    session.SawRelatedDialog = true;
                    returnedUnsavedSince = null;
                }
            }

            DocumentQueryResult result = await _queryService.QueryDocumentAsync(session.TopLevelHwnd, ct);
            if (result.Status == DocumentQueryStatus.ComBusy)
            {
                session.SawRelatedDialog = true;
                returnedUnsavedSince = null;
            }
            else if (result.Status == DocumentQueryStatus.Ok && result.Snapshot is not null)
            {
                DocumentSnapshot snap = result.Snapshot;

                if (snap.IsLocalFile && snap.IsSaved && !snap.IsBackgroundSaving)
                {
                    if (fg == 0 || fg == session.TopLevelHwnd)
                    {
                        if (_fileReadabilityChecker(snap.FullName).IsReadable)
                        {
                            PublishPopupReady(session, snap);
                            return;
                        }
                    }
                }
                else if (!snap.IsLocalFile && session.SawRelatedDialog && (fg == 0 || fg == session.TopLevelHwnd))
                {
                    // Save As dialog closed, COM responsive again, foreground back on editor,
                    // but document is still unsaved -> user cancelled Save As.
                    returnedUnsavedSince ??= DateTimeOffset.UtcNow;
                    if (DateTimeOffset.UtcNow - returnedUnsavedSince.Value >= _options.FirstSaveCancelGrace)
                    {
                        return;
                    }
                }
                else
                {
                    returnedUnsavedSince = null;
                }
            }
            else if (result.Status is DocumentQueryStatus.UnsupportedWindow or DocumentQueryStatus.NoDocument)
            {
                return;
            }

            await Task.Delay(_options.FirstSavePollInterval, ct);
        }
    }

    private bool IsForegroundStillTarget(nint targetHwnd)
    {
        nint fg = _queryService.GetForegroundWindowHandle();
        return fg == 0 || fg == targetHwnd;
    }

    private void PublishPopupReady(ActiveSession session, DocumentSnapshot snap)
    {
        PopupTarget target;
        lock (_stateLock)
        {
            if (_disposed || !_isEnabled || !ReferenceEquals(_activeSession, session) || session.RequestId != _currentRequestId)
            {
                return;
            }

            target = new PopupTarget(
                RequestId: session.RequestId,
                AppKind: snap.AppKind,
                TopLevelWindowHandle: snap.TopLevelWindowHandle,
                DocumentIdentity: snap.DocumentIdentity,
                FilePath: snap.FullName,
                FileName: Path.GetFileName(snap.FullName),
                ConfirmedAtUtc: DateTimeOffset.UtcNow);

            _visiblePopupTarget = target;
        }

        PopupReady?.Invoke(target);
    }

    private void DismissVisiblePopup(PopupDismissReason reason)
    {
        bool hadPopup;
        lock (_stateLock)
        {
            hadPopup = _visiblePopupTarget is not null;
            _visiblePopupTarget = null;
        }

        if (hadPopup)
        {
            PopupDismissRequested?.Invoke(reason);
        }
    }

    private bool IsCurrentSession(ActiveSession session)
    {
        lock (_stateLock)
        {
            return !_disposed && _isEnabled && ReferenceEquals(_activeSession, session) && session.RequestId == _currentRequestId;
        }
    }

    private void CancelActiveSessionLocked()
    {
        if (_activeSession is not null)
        {
            try
            {
                _activeSession.Cts.Cancel();
            }
            catch
            {
                // Ignore
            }

            _activeSession = null;
        }
    }

    public void Dispose()
    {
        lock (_stateLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            CancelActiveSessionLocked();
            _visiblePopupTarget = null;
        }
    }

    private sealed class ActiveSession
    {
        public ActiveSession(long requestId, nint topLevelHwnd)
        {
            RequestId = requestId;
            TopLevelHwnd = topLevelHwnd;
            Cts = new CancellationTokenSource();
        }

        public long RequestId { get; }
        public nint TopLevelHwnd { get; }
        public CancellationTokenSource Cts { get; }
        public bool SawRelatedDialog { get; set; }
    }
}
