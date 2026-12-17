using System.IO;
using SavePop.Core.Interfaces;
using SavePop.Core.Models;
using SavePop.Core.Services;

namespace SavePop.Core.Tests;

public class EdgePdfTests
{
    [Theory]
    [InlineData(@"C:/Users/Test/中文%20目录/测试%20样本.pdf", @"C:\Users\Test\中文 目录\测试 样本.pdf")]
    [InlineData(@"file:///C:/Users/Test/%E4%B8%AD%E6%96%87%20%E7%9B%AE%E5%BD%95/a.pdf", @"C:\Users\Test\中文 目录\a.pdf")]
    [InlineData(@"E:/Docs/report.pdf#page=5", @"E:\Docs\report.pdf")]
    [InlineData(@"E:/Docs/50%报告.pdf", @"E:\Docs\50%报告.pdf")]
    [InlineData(@"\\fileserver\share\docs\spec.PDF", @"\\fileserver\share\docs\spec.PDF")]
    public void TryParseLocalPdfPath_ParsesValidLocalPdfUrls(string raw, string expected)
    {
        string? parsed = EdgePdfPathParser.TryParseLocalPdfPath(raw);
        Assert.NotNull(parsed);
        Assert.True(LocalPathValidator.PathsEqual(parsed, expected), $"Expected {expected}, got {parsed}");
    }

    [Theory]
    [InlineData("https://example.com/file.pdf")]
    [InlineData("http://localhost:8080/a.pdf")]
    [InlineData("edge://settings/downloads")]
    [InlineData("chrome://extensions")]
    [InlineData("blob:https://example.com/1234")]
    [InlineData(@"C:/Users/Test/index.html")]
    [InlineData(@"C:/Users/Test/report.docx")]
    [InlineData("just typing something.pdf")]
    [InlineData("")]
    public void TryParseLocalPdfPath_RejectsNonLocalOrNonPdfValues(string raw)
    {
        Assert.Null(EdgePdfPathParser.TryParseLocalPdfPath(raw));
    }

    [Fact]
    public async Task EdgePdf_WaitsForInPlaceWriteSettle_ThenEmitsPopup()
    {
        const nint hwnd = 5001;
        string path = @"E:\Docs\批注 样本.pdf";
        int fileCheckCount = 0;

        var query = new FakeEdgeQueryService(hwnd, path);
        var options = new SaveMonitorOptions
        {
            EdgePdfStabilizationDelay = TimeSpan.FromMilliseconds(30),
            EdgePdfSettleInterval = TimeSpan.FromMilliseconds(20),
            NormalSaveTimeout = TimeSpan.FromMilliseconds(500)
        };

        DateTime t0 = DateTime.UtcNow;
        LocalFileCheckResult CheckFile(string? p)
        {
            fileCheckCount++;
            return fileCheckCount switch
            {
                1 => new LocalFileCheckResult(LocalFileCheckStatus.Readable, path, 1000, t0),
                2 => new LocalFileCheckResult(LocalFileCheckStatus.Unreadable, path, 0, t0),
                3 => new LocalFileCheckResult(LocalFileCheckStatus.Readable, path, 1450, t0.AddMilliseconds(50)),
                _ => new LocalFileCheckResult(LocalFileCheckStatus.Readable, path, 1450, t0.AddMilliseconds(50))
            };
        }

        using var coordinator = new SaveMonitorCoordinator(query, new DummyClipboard(), options, CheckFile);
        var ready = new TaskCompletionSource<PopupTarget>();
        coordinator.PopupReady += t => ready.TrySetResult(t);

        coordinator.OnSaveShortcutPressed(hwnd);
        PopupTarget target = await ready.Task.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Equal(OfficeAppKind.EdgePdf, target.AppKind);
        Assert.Equal(path, target.FilePath);
        Assert.True(fileCheckCount >= 4);
    }

    [Fact]
    public async Task EdgePdf_DoesNotShowPopup_WhenSaveAsDialogTakesForeground()
    {
        const nint hwnd = 5002;
        const nint saveDialogHwnd = 9502;
        string path = @"E:\Docs\另存.pdf";

        var query = new FakeEdgeQueryService(hwnd, path)
        {
            OwnedDialogHwnd = saveDialogHwnd
        };

        var options = new SaveMonitorOptions
        {
            EdgePdfStabilizationDelay = TimeSpan.FromMilliseconds(60),
            EdgePdfSettleInterval = TimeSpan.FromMilliseconds(20),
            NormalSaveTimeout = TimeSpan.FromMilliseconds(300)
        };

        using var coordinator = new SaveMonitorCoordinator(
            query,
            new DummyClipboard(),
            options,
            _ => new LocalFileCheckResult(LocalFileCheckStatus.Readable, path, 1024, DateTime.UtcNow));

        bool popped = false;
        coordinator.PopupReady += _ => popped = true;

        coordinator.OnSaveShortcutPressed(hwnd);
        await Task.Delay(15);
        // Simulate Edge opening #32770 Save As dialog
        query.ForegroundHwnd = saveDialogHwnd;
        coordinator.OnForegroundWindowChanged(saveDialogHwnd);

        await Task.Delay(180);
        Assert.False(popped);
    }

    private sealed class FakeEdgeQueryService : IDocumentQueryService
    {
        private readonly nint _hwnd;
        private readonly string _path;

        public FakeEdgeQueryService(nint hwnd, string path)
        {
            _hwnd = hwnd;
            _path = path;
            ForegroundHwnd = hwnd;
        }

        public nint ForegroundHwnd { get; set; }
        public nint OwnedDialogHwnd { get; set; }

        public bool IsSupportedWindow(nint topLevelHwnd) => topLevelHwnd == _hwnd;

        public bool IsOwnedDialogOrRelatedWindow(nint candidateHwnd, nint trackedTopLevelHwnd) =>
            candidateHwnd == trackedTopLevelHwnd || (OwnedDialogHwnd != 0 && candidateHwnd == OwnedDialogHwnd);

        public bool IsWindowAlive(nint hwnd) => hwnd == _hwnd;

        public nint GetForegroundWindowHandle() => ForegroundHwnd;

        public Task<DocumentQueryResult> QueryDocumentAsync(nint topLevelHwnd, CancellationToken cancellationToken = default)
        {
            var snap = new DocumentSnapshot(
                OfficeAppKind.EdgePdf,
                _hwnd,
                $"EdgePdf|hwnd:0x{_hwnd:X}|path:{_path.ToUpperInvariant()}",
                Path.GetFileName(_path),
                Path.GetDirectoryName(_path) ?? string.Empty,
                _path,
                IsSaved: true,
                IsBackgroundSaving: false,
                IsLocalFile: true,
                IsReadOnly: false,
                CapturedAtUtc: DateTimeOffset.UtcNow);
            return Task.FromResult(DocumentQueryResult.Ok(snap));
        }

        public void Dispose() { }
    }

    private sealed class DummyClipboard : IFileClipboardService
    {
        public ClipboardCopyResult CopyFileToClipboard(string filePath) =>
            new(ClipboardCopyStatus.Success, "已复制");
    }
}
