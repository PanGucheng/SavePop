using SavePop.Core.Interfaces;
using SavePop.Core.Models;
using SavePop.Core.Services;

namespace SavePop.Core.Tests;

public class SaveMonitorCoordinatorTests
{
    private static SaveMonitorOptions FastOptions => new()
    {
        NormalSaveTimeout = TimeSpan.FromMilliseconds(350),
        FirstSaveTimeout = TimeSpan.FromMilliseconds(600),
        StabilizationDelay = TimeSpan.FromMilliseconds(20),
        NormalPollInterval = TimeSpan.FromMilliseconds(15),
        FirstSavePollInterval = TimeSpan.FromMilliseconds(20),
        InitialComBusyGrace = TimeSpan.FromMilliseconds(80),
        FirstSaveCancelGrace = TimeSpan.FromMilliseconds(80)
    };

    private static DocumentSnapshot MakeSnapshot(
        nint hwnd,
        string fullName,
        bool isSaved,
        bool isBgSaving = false,
        bool isLocal = true,
        bool isReadOnly = false,
        OfficeAppKind kind = OfficeAppKind.Word)
    {
        string dir = isLocal ? (Path.GetDirectoryName(fullName) ?? string.Empty) : string.Empty;
        string name = Path.GetFileName(fullName);
        string identity = isLocal
            ? $"{kind}|hwnd:0x{hwnd:X}|path:{fullName.ToUpperInvariant()}"
            : $"{kind}|hwnd:0x{hwnd:X}|unsaved:{name.ToUpperInvariant()}";

        return new DocumentSnapshot(
            kind,
            hwnd,
            identity,
            name,
            dir,
            fullName,
            isSaved,
            isBgSaving,
            isLocal,
            isReadOnly,
            DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task ModifiedDoc_WaitsForBackgroundSaveAndSavedTrue_ThenEmitsPopup()
    {
        const nint hwnd = 1001;
        string path = @"C:\Docs\报告.docx";
        int call = 0;

        var fakeQuery = new FakeDocumentQueryService(hwnd)
        {
            QueryHandler = _ =>
            {
                call++;
                return call switch
                {
                    1 => DocumentQueryResult.Ok(MakeSnapshot(hwnd, path, isSaved: false)),
                    2 => DocumentQueryResult.Ok(MakeSnapshot(hwnd, path, isSaved: false, isBgSaving: true)),
                    3 => DocumentQueryResult.Ok(MakeSnapshot(hwnd, path, isSaved: true, isBgSaving: true)),
                    _ => DocumentQueryResult.Ok(MakeSnapshot(hwnd, path, isSaved: true, isBgSaving: false))
                };
            }
        };

        using var coordinator = new SaveMonitorCoordinator(
            fakeQuery,
            new FakeClipboardService(),
            FastOptions,
            AlwaysReadable);

        var tcs = new TaskCompletionSource<PopupTarget>();
        coordinator.PopupReady += t => tcs.TrySetResult(t);

        coordinator.OnSaveShortcutPressed(hwnd);
        PopupTarget target = await tcs.Task.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Equal(path, target.FilePath);
        Assert.True(call >= 4);
    }

    [Fact]
    public async Task AlreadySavedUnmodifiedDoc_ShowsPopupWithoutWaitingForTimestampChange()
    {
        const nint hwnd = 1002;
        string path = @"C:\Docs\已保存.docx";

        var fakeQuery = new FakeDocumentQueryService(hwnd)
        {
            QueryHandler = _ => DocumentQueryResult.Ok(MakeSnapshot(hwnd, path, isSaved: true))
        };

        using var coordinator = new SaveMonitorCoordinator(
            fakeQuery,
            new FakeClipboardService(),
            FastOptions,
            AlwaysReadable);

        var tcs = new TaskCompletionSource<PopupTarget>();
        coordinator.PopupReady += t => tcs.TrySetResult(t);

        coordinator.OnSaveShortcutPressed(hwnd);
        PopupTarget target = await tcs.Task.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Equal(path, target.FilePath);
    }

    [Fact]
    public async Task FirstSaveAs_SurvivesOwnedDialogAndTyping_ThenShowsPopupWhenSaved()
    {
        const nint hwnd = 1003;
        const nint saveDialogHwnd = 9003;
        string savedPath = @"C:\Docs\新建保存.docx";
        int call = 0;

        var fakeQuery = new FakeDocumentQueryService(hwnd)
        {
            OwnedDialogs = { (saveDialogHwnd, hwnd) },
            QueryHandler = _ =>
            {
                call++;
                if (call == 1)
                {
                    return DocumentQueryResult.Ok(MakeSnapshot(hwnd, "文档1", isSaved: false, isLocal: false));
                }

                if (call <= 4)
                {
                    return DocumentQueryResult.ComBusy("Save As modal dialog open");
                }

                return DocumentQueryResult.Ok(MakeSnapshot(hwnd, savedPath, isSaved: true, isLocal: true));
            }
        };

        using var coordinator = new SaveMonitorCoordinator(
            fakeQuery,
            new FakeClipboardService(),
            FastOptions,
            AlwaysReadable);

        var tcs = new TaskCompletionSource<PopupTarget>();
        coordinator.PopupReady += t => tcs.TrySetResult(t);

        coordinator.OnSaveShortcutPressed(hwnd);
        await Task.Delay(30);

        // Foreground moves to owned Save As dialog + user types file name
        fakeQuery.ForegroundHwnd = saveDialogHwnd;
        coordinator.OnForegroundWindowChanged(saveDialogHwnd);
        coordinator.OnTypingActivityDetected();

        await Task.Delay(60);

        // Save As finishes, foreground returns to Word window
        fakeQuery.ForegroundHwnd = hwnd;
        coordinator.OnForegroundWindowChanged(hwnd);

        PopupTarget target = await tcs.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(savedPath, target.FilePath);
    }

    [Fact]
    public async Task FirstSaveAs_CancelledByUser_DoesNotShowPopup()
    {
        const nint hwnd = 1004;
        const nint saveDialogHwnd = 9004;
        int call = 0;

        var fakeQuery = new FakeDocumentQueryService(hwnd)
        {
            OwnedDialogs = { (saveDialogHwnd, hwnd) },
            QueryHandler = _ =>
            {
                call++;
                if (call <= 2)
                {
                    return DocumentQueryResult.Ok(MakeSnapshot(hwnd, "文档1", isSaved: false, isLocal: false));
                }

                if (call == 3)
                {
                    return DocumentQueryResult.ComBusy("Save As open");
                }

                // Dialog closed, still unsaved
                return DocumentQueryResult.Ok(MakeSnapshot(hwnd, "文档1", isSaved: false, isLocal: false));
            }
        };

        using var coordinator = new SaveMonitorCoordinator(
            fakeQuery,
            new FakeClipboardService(),
            FastOptions,
            AlwaysReadable);

        bool showedPopup = false;
        coordinator.PopupReady += _ => showedPopup = true;

        coordinator.OnSaveShortcutPressed(hwnd);
        await Task.Delay(30);
        fakeQuery.ForegroundHwnd = saveDialogHwnd;
        coordinator.OnForegroundWindowChanged(saveDialogHwnd);
        await Task.Delay(30);
        fakeQuery.ForegroundHwnd = hwnd;
        coordinator.OnForegroundWindowChanged(hwnd);

        await Task.Delay(250);
        Assert.False(showedPopup);
    }

    [Fact]
    public async Task SaveFailure_RemainsUnsavedUntilTimeout_DoesNotShowPopup()
    {
        const nint hwnd = 1005;
        string path = @"C:\Docs\只读失败.docx";

        var fakeQuery = new FakeDocumentQueryService(hwnd)
        {
            QueryHandler = _ => DocumentQueryResult.Ok(MakeSnapshot(hwnd, path, isSaved: false))
        };

        using var coordinator = new SaveMonitorCoordinator(
            fakeQuery,
            new FakeClipboardService(),
            FastOptions,
            AlwaysReadable);

        bool showedPopup = false;
        coordinator.PopupReady += _ => showedPopup = true;

        coordinator.OnSaveShortcutPressed(hwnd);
        await Task.Delay(450);

        Assert.False(showedPopup);
    }

    [Fact]
    public async Task ConsecutiveCtrlS_SupersedesEarlierRequestAndRefreshesWithLatest()
    {
        const nint hwnd = 1006;
        string path = @"C:\Docs\连按.docx";
        var fakeQuery = new FakeDocumentQueryService(hwnd)
        {
            QueryHandler = _ => DocumentQueryResult.Ok(MakeSnapshot(hwnd, path, isSaved: true))
        };

        using var coordinator = new SaveMonitorCoordinator(
            fakeQuery,
            new FakeClipboardService(),
            FastOptions,
            AlwaysReadable);

        var targets = new List<PopupTarget>();
        var secondReady = new TaskCompletionSource<PopupTarget>();
        coordinator.PopupReady += t =>
        {
            targets.Add(t);
            if (t.RequestId == 2)
            {
                secondReady.TrySetResult(t);
            }
        };

        coordinator.OnSaveShortcutPressed(hwnd);
        await Task.Delay(5);
        coordinator.OnSaveShortcutPressed(hwnd);

        PopupTarget latest = await secondReady.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(2, latest.RequestId);
        Assert.DoesNotContain(targets, t => t.RequestId == 1);
    }

    [Fact]
    public async Task SwitchingToAnotherWindow_CancelsPendingTaskAndDismissesPopup()
    {
        const nint hwndA = 1007;
        const nint hwndB = 2007;
        string pathA = @"C:\Docs\A.docx";

        var fakeQuery = new FakeDocumentQueryService(hwndA)
        {
            QueryHandler = _ => DocumentQueryResult.Ok(MakeSnapshot(hwndA, pathA, isSaved: true))
        };

        using var coordinator = new SaveMonitorCoordinator(
            fakeQuery,
            new FakeClipboardService(),
            FastOptions,
            AlwaysReadable);

        var ready = new TaskCompletionSource<PopupTarget>();
        var dismissed = new TaskCompletionSource<PopupDismissReason>();
        coordinator.PopupReady += t => ready.TrySetResult(t);
        coordinator.PopupDismissRequested += r => dismissed.TrySetResult(r);

        coordinator.OnSaveShortcutPressed(hwndA);
        _ = await ready.Task.WaitAsync(TimeSpan.FromSeconds(2));

        // Switch to another window
        fakeQuery.ForegroundHwnd = hwndB;
        coordinator.OnForegroundWindowChanged(hwndB);

        PopupDismissReason reason = await dismissed.Task.WaitAsync(TimeSpan.FromSeconds(1));
        Assert.Equal(PopupDismissReason.ForegroundChanged, reason);
    }

    [Fact]
    public async Task UnsupportedAppCtrlS_IsIgnored()
    {
        const nint notepadHwnd = 8888;
        var fakeQuery = new FakeDocumentQueryService(supportedHwnd: 1001)
        {
            ForegroundHwnd = notepadHwnd
        };

        using var coordinator = new SaveMonitorCoordinator(
            fakeQuery,
            new FakeClipboardService(),
            FastOptions,
            AlwaysReadable);

        bool showedPopup = false;
        coordinator.PopupReady += _ => showedPopup = true;

        coordinator.OnSaveShortcutPressed(notepadHwnd);
        await Task.Delay(100);
        Assert.False(showedPopup);
    }

    [Fact]
    public async Task ExecuteCopy_ReverifiesState_RefusesModifiedOrSwitchedOrMissing_AndCopiesWhenValid()
    {
        const nint hwnd = 1008;
        string path = @"C:\Docs\核对.docx";
        DocumentSnapshot currentSnap = MakeSnapshot(hwnd, path, isSaved: true);
        LocalFileCheckResult currentFileCheck = new(LocalFileCheckStatus.Readable, path, 1024, DateTime.UtcNow);

        var fakeQuery = new FakeDocumentQueryService(hwnd)
        {
            QueryHandler = _ => DocumentQueryResult.Ok(currentSnap)
        };
        var fakeClipboard = new FakeClipboardService();

        using var coordinator = new SaveMonitorCoordinator(
            fakeQuery,
            fakeClipboard,
            FastOptions,
            _ => currentFileCheck);

        var ready = new TaskCompletionSource<PopupTarget>();
        coordinator.PopupReady += t => ready.TrySetResult(t);

        coordinator.OnSaveShortcutPressed(hwnd);
        PopupTarget target = await ready.Task.WaitAsync(TimeSpan.FromSeconds(2));

        // 1. Valid copy succeeds
        ClipboardCopyResult ok = await coordinator.ExecuteCopyAsync(target);
        Assert.True(ok.IsSuccess);
        Assert.Equal(path, fakeClipboard.LastCopiedPath);

        // 2. Document modified since save -> refused
        currentSnap = MakeSnapshot(hwnd, path, isSaved: false);
        ClipboardCopyResult dirty = await coordinator.ExecuteCopyAsync(target);
        Assert.False(dirty.IsSuccess);

        // 3. Document switched to another file with same name in another dir -> refused
        currentSnap = MakeSnapshot(hwnd, @"D:\Other\核对.docx", isSaved: true);
        ClipboardCopyResult switched = await coordinator.ExecuteCopyAsync(target);
        Assert.False(switched.IsSuccess);

        // 4. File missing on disk -> refused
        currentSnap = MakeSnapshot(hwnd, path, isSaved: true);
        currentFileCheck = new LocalFileCheckResult(LocalFileCheckStatus.NotFound, path);
        ClipboardCopyResult missing = await coordinator.ExecuteCopyAsync(target);
        Assert.Equal(ClipboardCopyStatus.FileNotFound, missing.Status);

        // 5. Clipboard busy -> reports busy
        currentFileCheck = new LocalFileCheckResult(LocalFileCheckStatus.Readable, path, 1024, DateTime.UtcNow);
        fakeClipboard.NextResult = new ClipboardCopyResult(ClipboardCopyStatus.Busy, "剪贴板忙");
        ClipboardCopyResult busy = await coordinator.ExecuteCopyAsync(target);
        Assert.Equal(ClipboardCopyStatus.Busy, busy.Status);
    }

    [Fact]
    public async Task EscapeAndTyping_DismissVisiblePopupImmediately()
    {
        const nint hwnd = 1009;
        string path = @"C:\Docs\隐藏.docx";
        var fakeQuery = new FakeDocumentQueryService(hwnd)
        {
            QueryHandler = _ => DocumentQueryResult.Ok(MakeSnapshot(hwnd, path, isSaved: true))
        };

        using var coordinator = new SaveMonitorCoordinator(
            fakeQuery,
            new FakeClipboardService(),
            FastOptions,
            AlwaysReadable);

        var ready1 = new TaskCompletionSource<PopupTarget>();
        var reasons = new List<PopupDismissReason>();
        coordinator.PopupReady += t => ready1.TrySetResult(t);
        coordinator.PopupDismissRequested += r => reasons.Add(r);

        coordinator.OnSaveShortcutPressed(hwnd);
        _ = await ready1.Task.WaitAsync(TimeSpan.FromSeconds(2));

        coordinator.OnEscapePressed();
        Assert.Contains(PopupDismissReason.EscapePressed, reasons);

        // Trigger again and dismiss via typing
        var ready2 = new TaskCompletionSource<PopupTarget>();
        coordinator.PopupReady += t => ready2.TrySetResult(t);
        coordinator.OnSaveShortcutPressed(hwnd);
        _ = await ready2.Task.WaitAsync(TimeSpan.FromSeconds(2));

        coordinator.OnTypingActivityDetected();
        Assert.Contains(PopupDismissReason.TypingActivity, reasons);
    }

    [Fact]
    public async Task OutsideClick_DismissesVisiblePopupImmediately()
    {
        const nint hwnd = 1010;
        string path = @"C:\Docs\点外隐藏.docx";
        var fakeQuery = new FakeDocumentQueryService(hwnd)
        {
            QueryHandler = _ => DocumentQueryResult.Ok(MakeSnapshot(hwnd, path, isSaved: true))
        };

        using var coordinator = new SaveMonitorCoordinator(
            fakeQuery,
            new FakeClipboardService(),
            FastOptions,
            AlwaysReadable);

        var ready = new TaskCompletionSource<PopupTarget>();
        var dismissed = new TaskCompletionSource<PopupDismissReason>();
        coordinator.PopupReady += t => ready.TrySetResult(t);
        coordinator.PopupDismissRequested += r => dismissed.TrySetResult(r);

        coordinator.OnSaveShortcutPressed(hwnd);
        _ = await ready.Task.WaitAsync(TimeSpan.FromSeconds(2));

        coordinator.OnOutsideClickDetected();
        PopupDismissReason reason = await dismissed.Task.WaitAsync(TimeSpan.FromSeconds(1));
        Assert.Equal(PopupDismissReason.OutsideClick, reason);
    }

    [Fact]
    public async Task CtrlCShortcut_WordRespectsSelection_ExcelAndEdgePdfTakeOverAggressively()
    {
        const nint hwndWord = 1011;
        string wordPath = @"C:\Docs\文字.docx";
        bool wordHasSelection = true;

        var wordQuery = new FakeDocumentQueryService(hwndWord)
        {
            QueryHandler = _ => DocumentQueryResult.Ok(
                MakeSnapshot(hwndWord, wordPath, isSaved: true, kind: OfficeAppKind.Word) with
                {
                    HasActiveSelection = wordHasSelection
                })
        };
        var clipboard = new FakeClipboardService();
        var fastCtrlCOptions = FastOptions with { CtrlCClipboardSettleDelay = TimeSpan.FromMilliseconds(15) };

        using var wordCoord = new SaveMonitorCoordinator(wordQuery, clipboard, fastCtrlCOptions, AlwaysReadable);
        var ready = new TaskCompletionSource<PopupTarget>();
        var quickCopy = new TaskCompletionSource<PopupTarget>();
        wordCoord.PopupReady += t => ready.TrySetResult(t);
        wordCoord.QuickCopyRequested += t => quickCopy.TrySetResult(t);

        wordCoord.OnSaveShortcutPressed(hwndWord);
        PopupTarget wordTarget = await ready.Task.WaitAsync(TimeSpan.FromSeconds(2));

        wordCoord.OnCopyShortcutPressed();
        PopupTarget qcTarget = await quickCopy.Task.WaitAsync(TimeSpan.FromSeconds(1));
        Assert.Equal(wordTarget.RequestId, qcTarget.RequestId);

        // Default CtrlCOverrideSelection = true -> even Word with active selection copies file
        ClipboardCopyResult overriddenWord = await wordCoord.ExecuteCopyAsync(qcTarget, viaCtrlCShortcut: true);
        Assert.True(overriddenWord.IsSuccess);
        Assert.Equal(wordPath, clipboard.LastCopiedPath);

        // When CtrlCOverrideSelection = false -> Word with active selection skips file copy
        clipboard.LastCopiedPath = null;
        wordCoord.CtrlCOverrideSelection = false;
        ClipboardCopyResult skipped = await wordCoord.ExecuteCopyAsync(qcTarget, viaCtrlCShortcut: true);
        Assert.Equal(ClipboardCopyStatus.SkippedSelection, skipped.Status);
        Assert.Null(clipboard.LastCopiedPath);

        // Word without selection -> copies file
        wordHasSelection = false;
        ClipboardCopyResult copiedWord = await wordCoord.ExecuteCopyAsync(qcTarget, viaCtrlCShortcut: true);
        Assert.True(copiedWord.IsSuccess);
        Assert.Equal(wordPath, clipboard.LastCopiedPath);

        // Excel aggressive takeover even when selection flag is true
        const nint hwndExcel = 1012;
        string excelPath = @"C:\Docs\表格.xlsx";
        var excelQuery = new FakeDocumentQueryService(hwndExcel)
        {
            QueryHandler = _ => DocumentQueryResult.Ok(
                MakeSnapshot(hwndExcel, excelPath, isSaved: true, kind: OfficeAppKind.Excel) with
                {
                    HasActiveSelection = true
                })
        };
        using var excelCoord = new SaveMonitorCoordinator(excelQuery, clipboard, fastCtrlCOptions, AlwaysReadable);
        var readyExcel = new TaskCompletionSource<PopupTarget>();
        excelCoord.PopupReady += t => readyExcel.TrySetResult(t);
        excelCoord.OnSaveShortcutPressed(hwndExcel);
        PopupTarget excelTarget = await readyExcel.Task.WaitAsync(TimeSpan.FromSeconds(2));

        ClipboardCopyResult copiedExcel = await excelCoord.ExecuteCopyAsync(excelTarget, viaCtrlCShortcut: true);
        Assert.True(copiedExcel.IsSuccess);
        Assert.Equal(excelPath, clipboard.LastCopiedPath);

        // When CtrlCCopyEnabled is false -> dismisses instead of raising QuickCopyRequested
        excelCoord.CtrlCCopyEnabled = false;
        bool triggeredQuick = false;
        var dismissedExcel = new TaskCompletionSource<PopupDismissReason>();
        excelCoord.QuickCopyRequested += _ => triggeredQuick = true;
        excelCoord.PopupDismissRequested += r => dismissedExcel.TrySetResult(r);

        excelCoord.OnCopyShortcutPressed();
        Assert.Equal(PopupDismissReason.TypingActivity, await dismissedExcel.Task.WaitAsync(TimeSpan.FromSeconds(1)));
        Assert.False(triggeredQuick);
    }

    private static LocalFileCheckResult AlwaysReadable(string? path) =>
        new(LocalFileCheckStatus.Readable, path, 2048, DateTime.UtcNow);

    private sealed class FakeDocumentQueryService : IDocumentQueryService
    {
        private readonly HashSet<nint> _supportedHwnds = [];

        public FakeDocumentQueryService(nint supportedHwnd)
        {
            _supportedHwnds.Add(supportedHwnd);
            ForegroundHwnd = supportedHwnd;
        }

        public nint ForegroundHwnd { get; set; }
        public bool Alive { get; set; } = true;
        public HashSet<(nint Candidate, nint Owner)> OwnedDialogs { get; } = [];
        public Func<nint, DocumentQueryResult> QueryHandler { get; set; } = _ => DocumentQueryResult.Unsupported();

        public bool IsSupportedWindow(nint topLevelHwnd) => _supportedHwnds.Contains(topLevelHwnd);

        public bool IsOwnedDialogOrRelatedWindow(nint candidateHwnd, nint trackedTopLevelHwnd) =>
            candidateHwnd == trackedTopLevelHwnd || OwnedDialogs.Contains((candidateHwnd, trackedTopLevelHwnd));

        public bool IsWindowAlive(nint hwnd) => Alive;

        public nint GetForegroundWindowHandle() => ForegroundHwnd;

        public Task<DocumentQueryResult> QueryDocumentAsync(nint topLevelHwnd, CancellationToken cancellationToken = default) =>
            Task.FromResult(QueryHandler(topLevelHwnd));

        public void Dispose() { }
    }

    private sealed class FakeClipboardService : IFileClipboardService
    {
        public string? LastCopiedPath { get; set; }
        public ClipboardCopyResult? NextResult { get; set; }

        public ClipboardCopyResult CopyFileToClipboard(string filePath)
        {
            if (NextResult is not null)
            {
                return NextResult;
            }

            LastCopiedPath = filePath;
            return new ClipboardCopyResult(ClipboardCopyStatus.Success, "已复制");
        }
    }
}
