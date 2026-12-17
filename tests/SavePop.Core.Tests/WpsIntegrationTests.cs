using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using SavePop.Adapters.Com;
using SavePop.Adapters.Native;
using SavePop.Adapters.Office;
using SavePop.Core.Interfaces;
using SavePop.Core.Models;
using SavePop.Core.Services;

namespace SavePop.Core.Tests;

[Collection("ClipboardExclusive")]
[Trait("Category", "WpsIntegration")]
public class WpsIntegrationTests
{
    private static IDocumentAdapter[] CreateAllAdapters() =>
    [
        new WordDocumentAdapter(),
        new ExcelDocumentAdapter(),
        new PowerPointDocumentAdapter(),
        new WpsUnifiedDocumentAdapter()
    ];

    [Fact]
    public async Task WpsWriter_MultiTabSameFileName_TabSwitch_ModifySave_And_ClipboardCopy_ShouldSucceed()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"SavePop_WpsWriter_{Guid.NewGuid():N}");
        string dirA = Path.Combine(tempRoot, "WPS 目录 A");
        string dirB = Path.Combine(tempRoot, "WPS 目录 B");
        string pasteDir = Path.Combine(tempRoot, "粘贴 验证");
        Directory.CreateDirectory(dirA);
        Directory.CreateDirectory(dirB);
        Directory.CreateDirectory(pasteDir);

        string fileA = Path.Combine(dirA, "同名 报告.docx");
        string fileB = Path.Combine(dirB, "同名 报告.docx");

        object? wpsApp = null;
        object? docs = null;
        object? docA = null;
        object? docB = null;
        object? docUnsaved = null;

        try
        {
            Type? wpsType = Type.GetTypeFromProgID("KWPS.Application");
            Assert.NotNull(wpsType);

            wpsApp = Activator.CreateInstance(wpsType!);
            Assert.NotNull(wpsApp);
            SetProp(wpsApp!, "Visible", true);
            try { SetProp(wpsApp!, "DisplayAlerts", 0); } catch { }

            docs = GetProp(wpsApp!, "Documents");
            Assert.NotNull(docs);

            docA = Invoke(docs!, "Add");
            SetDocText(docA!, "WPS Writer Content A - 111111");
            Invoke(docA!, "SaveAs2", fileA);

            docB = Invoke(docs!, "Add");
            SetDocText(docB!, "WPS Writer Content B - 222222");
            Invoke(docB!, "SaveAs2", fileB);

            await Task.Delay(700);

            List<nint> wpsWindows = FindVisibleWpsTopWindows("OpusApp", "Prometheus");
            Assert.NotEmpty(wpsWindows);

            using var queryService = new OfficeDocumentQueryService(CreateAllAdapters());
            var clipboardService = new Win32FileClipboardService();

            // Active tab is Doc B
            nint activeHwnd = wpsWindows[0];
            Assert.True(queryService.IsSupportedWindow(activeHwnd));

            DocumentQueryResult resB = await queryService.QueryDocumentAsync(activeHwnd);
            Assert.Equal(DocumentQueryStatus.Ok, resB.Status);
            Assert.NotNull(resB.Snapshot);
            Assert.Equal(OfficeAppKind.WpsWriter, resB.Snapshot!.AppKind);
            Assert.True(resB.Snapshot.IsLocalFile);
            Assert.True(resB.Snapshot.IsSaved);
            Assert.True(LocalPathValidator.PathsEqual(resB.Snapshot.FullName, fileB),
                $"Expected {fileB}, got {resB.Snapshot.FullName}");
            // Verify 8.3 short path was expanded to long path
            Assert.DoesNotContain("~", resB.Snapshot.FullName);

            // Switch active tab to Doc A inside the SAME WPS window
            Invoke(docA!, "Activate");
            await Task.Delay(500);

            DocumentQueryResult resA = await queryService.QueryDocumentAsync(activeHwnd);
            Assert.Equal(DocumentQueryStatus.Ok, resA.Status);
            Assert.NotNull(resA.Snapshot);
            Assert.Equal(OfficeAppKind.WpsWriter, resA.Snapshot!.AppKind);
            Assert.True(LocalPathValidator.PathsEqual(resA.Snapshot.FullName, fileA),
                $"Expected {fileA}, got {resA.Snapshot.FullName}");
            Assert.NotEqual(resA.Snapshot.DocumentIdentity, resB.Snapshot.DocumentIdentity);

            // Modify Doc A -> Saved=false -> Save -> Saved=true
            SetDocText(docA!, "WPS Writer Content A - Modified!");
            await Task.Delay(150);
            DocumentQueryResult dirtyA = await queryService.QueryDocumentAsync(activeHwnd);
            Assert.Equal(DocumentQueryStatus.Ok, dirtyA.Status);
            Assert.False(dirtyA.Snapshot!.IsSaved);

            Invoke(docA!, "Save");
            await Task.Delay(300);
            DocumentQueryResult savedA = await queryService.QueryDocumentAsync(activeHwnd);
            Assert.Equal(DocumentQueryStatus.Ok, savedA.Status);
            Assert.True(savedA.Snapshot!.IsSaved);

            // Clipboard copy & paste byte-identity check for A and B
            var swCopy = Stopwatch.StartNew();
            ClipboardCopyResult copyA = clipboardService.CopyFileToClipboard(savedA.Snapshot.FullName);
            swCopy.Stop();
            Assert.True(copyA.IsSuccess, copyA.Message);
            Assert.True(swCopy.ElapsedMilliseconds < 200, $"WPS Writer copy took {swCopy.ElapsedMilliseconds}ms");

            string[]? clipA = clipboardService.TryReadFileDropListFromClipboard();
            Assert.NotNull(clipA);
            Assert.Single(clipA!);
            Assert.True(LocalPathValidator.PathsEqual(clipA![0], fileA));
            Assert.Equal(1, clipboardService.TryReadPreferredDropEffect());

            string pastedA = Path.Combine(pasteDir, "pasted_A.docx");
            File.Copy(clipA[0], pastedA, true);
            Assert.Equal(ReadAllBytesShared(fileA), ReadAllBytesShared(pastedA));

            // Create unsaved tab and verify IsLocalFile == false
            docUnsaved = Invoke(docs!, "Add");
            SetDocText(docUnsaved!, "WPS Unsaved Draft");
            await Task.Delay(500);
            DocumentQueryResult unsavedRes = await queryService.QueryDocumentAsync(activeHwnd);
            Assert.Equal(DocumentQueryStatus.Ok, unsavedRes.Status);
            Assert.False(unsavedRes.Snapshot!.IsLocalFile);
        }
        finally
        {
            TryClose(docUnsaved, false);
            TryClose(docB, false);
            TryClose(docA, false);
            ComHelper.SafeReleaseComObject(docUnsaved);
            ComHelper.SafeReleaseComObject(docB);
            ComHelper.SafeReleaseComObject(docA);
            ComHelper.SafeReleaseComObject(docs);
            if (wpsApp is not null)
            {
                try { Invoke(wpsApp, "Quit"); } catch { }
                ComHelper.SafeReleaseComObject(wpsApp);
                wpsApp = null;
            }

            docUnsaved = docB = docA = docs = null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            await Task.Delay(600);
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
        }
    }

    [Fact]
    public async Task WpsSpreadsheets_ModifySave_Unsaved_And_ClipboardCopy_ShouldSucceed()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"SavePop_WpsEt_{Guid.NewGuid():N}");
        string dirA = Path.Combine(tempRoot, "WPS 表格 目录");
        string pasteDir = Path.Combine(tempRoot, "粘贴 验证");
        Directory.CreateDirectory(dirA);
        Directory.CreateDirectory(pasteDir);

        string fileA = Path.Combine(dirA, "季度 汇总.xlsx");

        object? etApp = null;
        object? workbooks = null;
        object? wbA = null;
        object? wbUnsaved = null;

        try
        {
            Type? etType = Type.GetTypeFromProgID("KET.Application");
            Assert.NotNull(etType);

            etApp = Activator.CreateInstance(etType!);
            Assert.NotNull(etApp);
            SetProp(etApp!, "Visible", true);
            SetProp(etApp!, "DisplayAlerts", false);

            workbooks = GetProp(etApp!, "Workbooks");
            Assert.NotNull(workbooks);

            wbA = Invoke(workbooks!, "Add");
            SetExcelCellA1(wbA!, "WPS ET Content 123");
            Invoke(wbA!, "SaveAs", fileA, 51);

            await Task.Delay(700);

            List<nint> etWindows = FindVisibleWpsTopWindows("XLMAIN", "Prometheus");
            Assert.NotEmpty(etWindows);

            using var queryService = new OfficeDocumentQueryService(CreateAllAdapters());
            var clipboardService = new Win32FileClipboardService();

            nint hwnd = etWindows[0];
            Assert.True(queryService.IsSupportedWindow(hwnd));

            DocumentQueryResult res = await queryService.QueryDocumentAsync(hwnd);
            Assert.Equal(DocumentQueryStatus.Ok, res.Status);
            Assert.NotNull(res.Snapshot);
            Assert.Equal(OfficeAppKind.WpsSpreadsheets, res.Snapshot!.AppKind);
            Assert.True(res.Snapshot.IsLocalFile);
            Assert.True(res.Snapshot.IsSaved);
            Assert.True(LocalPathValidator.PathsEqual(res.Snapshot.FullName, fileA));

            // Modify -> Saved=false -> Save -> Saved=true
            SetExcelCellA1(wbA!, "WPS ET Modified 456");
            await Task.Delay(150);
            DocumentQueryResult dirty = await queryService.QueryDocumentAsync(hwnd);
            Assert.Equal(DocumentQueryStatus.Ok, dirty.Status);
            Assert.False(dirty.Snapshot!.IsSaved);

            Invoke(wbA!, "Save");
            await Task.Delay(300);
            DocumentQueryResult saved = await queryService.QueryDocumentAsync(hwnd);
            Assert.Equal(DocumentQueryStatus.Ok, saved.Status);
            Assert.True(saved.Snapshot!.IsSaved);

            ClipboardCopyResult copy = clipboardService.CopyFileToClipboard(saved.Snapshot.FullName);
            Assert.True(copy.IsSuccess, copy.Message);
            string[]? clip = clipboardService.TryReadFileDropListFromClipboard();
            Assert.NotNull(clip);
            Assert.Single(clip!);
            Assert.True(LocalPathValidator.PathsEqual(clip![0], fileA));

            string pasted = Path.Combine(pasteDir, "pasted.xlsx");
            File.Copy(clip[0], pasted, true);
            Assert.Equal(ReadAllBytesShared(fileA), ReadAllBytesShared(pasted));

            // Unsaved workbook
            wbUnsaved = Invoke(workbooks!, "Add");
            await Task.Delay(500);
            DocumentQueryResult unsaved = await queryService.QueryDocumentAsync(hwnd);
            Assert.Equal(DocumentQueryStatus.Ok, unsaved.Status);
            Assert.False(unsaved.Snapshot!.IsLocalFile);
        }
        finally
        {
            TryClose(wbUnsaved, false);
            TryClose(wbA, false);
            ComHelper.SafeReleaseComObject(wbUnsaved);
            ComHelper.SafeReleaseComObject(wbA);
            ComHelper.SafeReleaseComObject(workbooks);
            if (etApp is not null)
            {
                try { Invoke(etApp, "Quit"); } catch { }
                ComHelper.SafeReleaseComObject(etApp);
                etApp = null;
            }

            wbUnsaved = wbA = workbooks = null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            await Task.Delay(600);
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
        }
    }

    [Fact]
    public async Task WpsPresentation_ModifySave_Unsaved_And_ClipboardCopy_ShouldSucceed()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"SavePop_WpsWpp_{Guid.NewGuid():N}");
        string dirA = Path.Combine(tempRoot, "WPS 演示 目录");
        string pasteDir = Path.Combine(tempRoot, "粘贴 验证");
        Directory.CreateDirectory(dirA);
        Directory.CreateDirectory(pasteDir);

        string fileA = Path.Combine(dirA, "项目 方案.pptx");

        object? wppApp = null;
        object? presentations = null;
        object? presA = null;
        object? presUnsaved = null;

        try
        {
            Type? wppType = Type.GetTypeFromProgID("KWPP.Application");
            Assert.NotNull(wppType);

            wppApp = Activator.CreateInstance(wppType!);
            Assert.NotNull(wppApp);
            SetProp(wppApp!, "Visible", -1);

            presentations = GetProp(wppApp!, "Presentations");
            Assert.NotNull(presentations);

            presA = Invoke(presentations!, "Add", -1);
            AddSlide(presA!);
            Invoke(presA!, "SaveAs", fileA);

            await Task.Delay(700);

            List<nint> wppWindows = FindVisibleWpsTopWindows("PP12FrameClass", "PP11FrameClass", "PP10FrameClass", "Prometheus");
            Assert.NotEmpty(wppWindows);

            using var queryService = new OfficeDocumentQueryService(CreateAllAdapters());
            var clipboardService = new Win32FileClipboardService();

            nint hwnd = wppWindows[0];
            Assert.True(queryService.IsSupportedWindow(hwnd));

            DocumentQueryResult res = await queryService.QueryDocumentAsync(hwnd);
            Assert.Equal(DocumentQueryStatus.Ok, res.Status);
            Assert.NotNull(res.Snapshot);
            Assert.Equal(OfficeAppKind.WpsPresentation, res.Snapshot!.AppKind);
            Assert.True(res.Snapshot.IsLocalFile);
            Assert.True(res.Snapshot.IsSaved);
            Assert.True(LocalPathValidator.PathsEqual(res.Snapshot.FullName, fileA));

            // Modify -> Saved=false -> Save -> Saved=true
            AddSlide(presA!);
            await Task.Delay(150);
            DocumentQueryResult dirty = await queryService.QueryDocumentAsync(hwnd);
            Assert.Equal(DocumentQueryStatus.Ok, dirty.Status);
            Assert.False(dirty.Snapshot!.IsSaved);

            Invoke(presA!, "Save");
            await Task.Delay(300);
            DocumentQueryResult saved = await queryService.QueryDocumentAsync(hwnd);
            Assert.Equal(DocumentQueryStatus.Ok, saved.Status);
            Assert.True(saved.Snapshot!.IsSaved);

            ClipboardCopyResult copy = clipboardService.CopyFileToClipboard(saved.Snapshot.FullName);
            Assert.True(copy.IsSuccess, copy.Message);
            string[]? clip = clipboardService.TryReadFileDropListFromClipboard();
            Assert.NotNull(clip);
            Assert.Single(clip!);
            Assert.True(LocalPathValidator.PathsEqual(clip![0], fileA));

            string pasted = Path.Combine(pasteDir, "pasted.pptx");
            File.Copy(clip[0], pasted, true);
            Assert.Equal(ReadAllBytesShared(fileA), ReadAllBytesShared(pasted));

            // Unsaved presentation
            presUnsaved = Invoke(presentations!, "Add", -1);
            await Task.Delay(500);
            DocumentQueryResult unsaved = await queryService.QueryDocumentAsync(hwnd);
            Assert.Equal(DocumentQueryStatus.Ok, unsaved.Status);
            Assert.False(unsaved.Snapshot!.IsLocalFile);
        }
        finally
        {
            TryClosePresentation(presUnsaved);
            TryClosePresentation(presA);
            ComHelper.SafeReleaseComObject(presUnsaved);
            ComHelper.SafeReleaseComObject(presA);
            ComHelper.SafeReleaseComObject(presentations);
            if (wppApp is not null)
            {
                try { Invoke(wppApp, "Quit"); } catch { }
                ComHelper.SafeReleaseComObject(wppApp);
                wppApp = null;
            }

            presUnsaved = presA = presentations = null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            await Task.Delay(600);
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
        }
    }

    private static void SetDocText(object doc, string text)
    {
        object? content = null;
        try
        {
            content = GetProp(doc, "Content");
            if (content is not null) SetProp(content, "Text", text);
        }
        finally { ComHelper.SafeReleaseComObject(content); }
    }

    private static void SetExcelCellA1(object wb, string text)
    {
        object? sheets = null;
        object? sheet = null;
        object? range = null;
        try
        {
            sheets = GetProp(wb, "Worksheets");
            sheet = GetIndexedProp(sheets!, "Item", 1);
            range = GetIndexedProp(sheet!, "Range", "A1");
            SetProp(range!, "Value2", text);
        }
        finally
        {
            ComHelper.SafeReleaseComObject(range);
            ComHelper.SafeReleaseComObject(sheet);
            ComHelper.SafeReleaseComObject(sheets);
        }
    }

    private static void AddSlide(object pres)
    {
        object? slides = null;
        object? slide = null;
        try
        {
            slides = GetProp(pres, "Slides");
            int count = Convert.ToInt32(GetProp(slides!, "Count"));
            slide = Invoke(slides!, "Add", count + 1, 1);
        }
        finally
        {
            ComHelper.SafeReleaseComObject(slide);
            ComHelper.SafeReleaseComObject(slides);
        }
    }

    private static void TryClose(object? doc, bool saveChanges)
    {
        if (doc is null) return;
        try { Invoke(doc, "Close", saveChanges); } catch { }
    }

    private static void TryClosePresentation(object? pres)
    {
        if (pres is null) return;
        try { Invoke(pres, "Close"); } catch { }
    }

    private static byte[] ReadAllBytesShared(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var ms = new MemoryStream();
        fs.CopyTo(ms);
        return ms.ToArray();
    }

    private static object? GetProp(object target, string name) =>
        target.GetType().InvokeMember(name, BindingFlags.GetProperty, null, target, null);

    private static object? GetIndexedProp(object target, string name, params object[] args) =>
        target.GetType().InvokeMember(name, BindingFlags.GetProperty, null, target, args);

    private static void SetProp(object target, string name, object value) =>
        target.GetType().InvokeMember(name, BindingFlags.SetProperty, null, target, [value]);

    private static object? Invoke(object target, string name, params object[] args) =>
        target.GetType().InvokeMember(name, BindingFlags.InvokeMethod, null, target, args.Length == 0 ? null : args);

    private static List<nint> FindVisibleWpsTopWindows(params string[] classNames)
    {
        var set = new HashSet<string>(classNames, StringComparer.OrdinalIgnoreCase);
        var result = new List<nint>();
        EnumWindows((hwnd, _) =>
        {
            if (Win32WindowHelper.IsWindowVisibleHandle(hwnd) &&
                set.Contains(Win32WindowHelper.GetWindowClassName(hwnd)) &&
                Win32WindowHelper.IsWpsProcess(hwnd))
            {
                result.Add(hwnd);
            }

            return true;
        }, 0);
        return result;
    }

    private delegate bool EnumWindowsProc(nint hwnd, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, nint lParam);
}
