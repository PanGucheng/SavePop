using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using SavePop.Adapters.Com;
using SavePop.Adapters.Native;
using SavePop.Adapters.Office;
using SavePop.Core.Models;
using SavePop.Core.Services;

namespace SavePop.Core.Tests;

[Collection("ClipboardExclusive")]
[Trait("Category", "OfficeIntegration")]
public class OfficeExcelAndPptP4IntegrationTests
{
    [Fact]
    public async Task Excel_MultiWindow_SameFileName_Unsaved_ModifySave_And_ClipboardCopy_ShouldSucceed()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"SavePop_P4_Excel_{Guid.NewGuid():N}");
        string dirA = Path.Combine(tempRoot, "财务 目录 A");
        string dirB = Path.Combine(tempRoot, "财务 目录 B");
        string pasteDir = Path.Combine(tempRoot, "粘贴 验证");
        Directory.CreateDirectory(dirA);
        Directory.CreateDirectory(dirB);
        Directory.CreateDirectory(pasteDir);

        string fileA = Path.Combine(dirA, "同名 报表.xlsx");
        string fileB = Path.Combine(dirB, "同名 报表.xlsx");

        object? excelAppA = null;
        object? excelAppB = null;
        object? workbooksA = null;
        object? workbooksB = null;
        object? wbA = null;
        object? wbB = null;
        object? wbUnsaved = null;

        try
        {
            Type? excelType = Type.GetTypeFromProgID("Excel.Application");
            Assert.NotNull(excelType);

            // Note: A single EXCEL.EXE instance refuses to open two workbooks with the identical filename
            // even in different directories; use two separate Excel instances to test same-name disambiguation.
            excelAppA = Activator.CreateInstance(excelType!);
            Assert.NotNull(excelAppA);
            SetProp(excelAppA!, "Visible", true);
            SetProp(excelAppA!, "DisplayAlerts", false);

            workbooksA = GetProp(excelAppA!, "Workbooks");
            Assert.NotNull(workbooksA);

            wbA = Invoke(workbooksA!, "Add");
            SetExcelCellA1(wbA!, "SavePop Excel Dir A - 111");
            Invoke(wbA!, "SaveAs", fileA, 51); // xlOpenXMLWorkbook

            wbUnsaved = Invoke(workbooksA!, "Add");
            SetExcelCellA1(wbUnsaved!, "Unsaved Excel");

            excelAppB = Activator.CreateInstance(excelType!);
            Assert.NotNull(excelAppB);
            SetProp(excelAppB!, "Visible", true);
            SetProp(excelAppB!, "DisplayAlerts", false);

            workbooksB = GetProp(excelAppB!, "Workbooks");
            Assert.NotNull(workbooksB);

            wbB = Invoke(workbooksB!, "Add");
            SetExcelCellA1(wbB!, "SavePop Excel Dir B - 222");
            Invoke(wbB!, "SaveAs", fileB, 51); // xlOpenXMLWorkbook

            await Task.Delay(600);

            List<nint> xlWindows = FindTopLevelWindowsByClass("XLMAIN");
            Assert.True(xlWindows.Count >= 3, $"Expected >=3 XLMAIN windows, got {xlWindows.Count}");

            using var queryService = new OfficeDocumentQueryService([new ExcelDocumentAdapter()]);
            var clipboardService = new Win32FileClipboardService();

            var snapshots = new List<DocumentSnapshot>();
            foreach (nint hwnd in xlWindows)
            {
                Assert.True(queryService.IsSupportedWindow(hwnd));
                DocumentQueryResult res = await queryService.QueryDocumentAsync(hwnd);
                if (res.Status == DocumentQueryStatus.Ok && res.Snapshot is not null)
                {
                    snapshots.Add(res.Snapshot);
                }
            }

            DocumentSnapshot? snapA = snapshots.FirstOrDefault(s => LocalPathValidator.PathsEqual(s.FullName, fileA));
            DocumentSnapshot? snapB = snapshots.FirstOrDefault(s => LocalPathValidator.PathsEqual(s.FullName, fileB));
            DocumentSnapshot? snapUnsaved = snapshots.FirstOrDefault(s => !s.IsLocalFile && string.IsNullOrEmpty(s.DirectoryPath));

            Assert.NotNull(snapA);
            Assert.NotNull(snapB);
            Assert.NotNull(snapUnsaved);

            Assert.Equal(OfficeAppKind.Excel, snapA!.AppKind);
            Assert.True(snapA.IsSaved);
            Assert.True(snapB!.IsSaved);
            Assert.NotEqual(snapA.TopLevelWindowHandle, snapB.TopLevelWindowHandle);
            Assert.NotEqual(snapA.FullName, snapB.FullName);
            Assert.NotEqual(snapA.DocumentIdentity, snapB.DocumentIdentity);

            // Modify A -> Saved=false -> Save -> Saved=true
            SetExcelCellA1(wbA!, "SavePop Excel Dir A - Modified");
            await Task.Delay(150);
            DocumentQueryResult dirtyRes = await queryService.QueryDocumentAsync(snapA.TopLevelWindowHandle);
            Assert.Equal(DocumentQueryStatus.Ok, dirtyRes.Status);
            Assert.False(dirtyRes.Snapshot!.IsSaved);

            Invoke(wbA!, "Save");
            await Task.Delay(250);
            DocumentQueryResult savedRes = await queryService.QueryDocumentAsync(snapA.TopLevelWindowHandle);
            Assert.Equal(DocumentQueryStatus.Ok, savedRes.Status);
            Assert.True(savedRes.Snapshot!.IsSaved);

            // Copy & paste verification
            var swCopy = Stopwatch.StartNew();
            ClipboardCopyResult copyA = clipboardService.CopyFileToClipboard(snapA.FullName);
            swCopy.Stop();
            Assert.True(copyA.IsSuccess, copyA.Message);
            Assert.True(swCopy.ElapsedMilliseconds < 200, $"Excel copy took {swCopy.ElapsedMilliseconds}ms");

            string[]? clipA = clipboardService.TryReadFileDropListFromClipboard();
            Assert.NotNull(clipA);
            Assert.Single(clipA!);
            Assert.True(LocalPathValidator.PathsEqual(clipA![0], fileA));
            Assert.Equal(1, clipboardService.TryReadPreferredDropEffect());

            string pastedA = Path.Combine(pasteDir, "pasted_A.xlsx");
            File.Copy(clipA[0], pastedA, true);
            Assert.Equal(ReadAllBytesShared(fileA), ReadAllBytesShared(pastedA));

            // Copy B & confirm distinct content
            ClipboardCopyResult copyB = clipboardService.CopyFileToClipboard(snapB.FullName);
            Assert.True(copyB.IsSuccess, copyB.Message);
            string[]? clipB = clipboardService.TryReadFileDropListFromClipboard();
            Assert.NotNull(clipB);
            Assert.True(LocalPathValidator.PathsEqual(clipB![0], fileB));
            string pastedB = Path.Combine(pasteDir, "pasted_B.xlsx");
            File.Copy(clipB[0], pastedB, true);
            Assert.Equal(ReadAllBytesShared(fileB), ReadAllBytesShared(pastedB));
            Assert.NotEqual(ReadAllBytesShared(pastedA), ReadAllBytesShared(pastedB));
        }
        finally
        {
            TryCloseWorkbook(wbUnsaved);
            TryCloseWorkbook(wbB);
            TryCloseWorkbook(wbA);
            ComHelper.SafeReleaseComObject(wbUnsaved);
            ComHelper.SafeReleaseComObject(wbB);
            ComHelper.SafeReleaseComObject(wbA);
            ComHelper.SafeReleaseComObject(workbooksB);
            ComHelper.SafeReleaseComObject(workbooksA);

            if (excelAppB is not null)
            {
                try { Invoke(excelAppB, "Quit"); } catch { }
                ComHelper.SafeReleaseComObject(excelAppB);
                excelAppB = null;
            }

            if (excelAppA is not null)
            {
                try { Invoke(excelAppA, "Quit"); } catch { }
                ComHelper.SafeReleaseComObject(excelAppA);
                excelAppA = null;
            }

            wbUnsaved = null;
            wbB = null;
            wbA = null;
            workbooksB = null;
            workbooksA = null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            await Task.Delay(600);

            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
        }
    }

    [Fact]
    public async Task PowerPoint_MultiWindow_SameFileName_Unsaved_ModifySave_And_ClipboardCopy_ShouldSucceed()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"SavePop_P4_Ppt_{Guid.NewGuid():N}");
        string dirA = Path.Combine(tempRoot, "演示 目录 A");
        string dirB = Path.Combine(tempRoot, "演示 目录 B");
        string pasteDir = Path.Combine(tempRoot, "粘贴 验证");
        Directory.CreateDirectory(dirA);
        Directory.CreateDirectory(dirB);
        Directory.CreateDirectory(pasteDir);

        string fileA = Path.Combine(dirA, "同名 汇报.pptx");
        string fileB = Path.Combine(dirB, "同名 汇报.pptx");

        object? pptApp = null;
        object? presentations = null;
        object? presA = null;
        object? presB = null;
        object? presUnsaved = null;

        try
        {
            Type? pptType = Type.GetTypeFromProgID("PowerPoint.Application");
            Assert.NotNull(pptType);

            pptApp = Activator.CreateInstance(pptType!);
            Assert.NotNull(pptApp);
            // PowerPoint must be visible (-1 = msoTrue)
            SetProp(pptApp!, "Visible", -1);

            presentations = GetProp(pptApp!, "Presentations");
            Assert.NotNull(presentations);

            presA = Invoke(presentations!, "Add", -1);
            AddPptSlideWithTitle(presA!, "SavePop PPT Dir A - Alpha");
            Invoke(presA!, "SaveAs", fileA);

            presB = Invoke(presentations!, "Add", -1);
            AddPptSlideWithTitle(presB!, "SavePop PPT Dir B - Beta");
            Invoke(presB!, "SaveAs", fileB);

            presUnsaved = Invoke(presentations!, "Add", -1);
            AddPptSlideWithTitle(presUnsaved!, "Unsaved PPT");

            await Task.Delay(700);

            List<nint> pptWindows = FindTopLevelWindowsByClass("PPTFrameClass");
            Assert.True(pptWindows.Count >= 3, $"Expected >=3 PPTFrameClass windows, got {pptWindows.Count}");

            using var queryService = new OfficeDocumentQueryService([new PowerPointDocumentAdapter()]);
            var clipboardService = new Win32FileClipboardService();

            var snapshots = new List<DocumentSnapshot>();
            foreach (nint hwnd in pptWindows)
            {
                Assert.True(queryService.IsSupportedWindow(hwnd));
                DocumentQueryResult res = await queryService.QueryDocumentAsync(hwnd);
                if (res.Status == DocumentQueryStatus.Ok && res.Snapshot is not null)
                {
                    snapshots.Add(res.Snapshot);
                }
            }

            DocumentSnapshot? snapA = snapshots.FirstOrDefault(s => LocalPathValidator.PathsEqual(s.FullName, fileA));
            DocumentSnapshot? snapB = snapshots.FirstOrDefault(s => LocalPathValidator.PathsEqual(s.FullName, fileB));
            DocumentSnapshot? snapUnsaved = snapshots.FirstOrDefault(s => !s.IsLocalFile && string.IsNullOrEmpty(s.DirectoryPath));

            Assert.NotNull(snapA);
            Assert.NotNull(snapB);
            Assert.NotNull(snapUnsaved);

            Assert.Equal(OfficeAppKind.PowerPoint, snapA!.AppKind);
            Assert.True(snapA.IsSaved);
            Assert.True(snapB!.IsSaved);
            Assert.NotEqual(snapA.TopLevelWindowHandle, snapB.TopLevelWindowHandle);
            Assert.NotEqual(snapA.FullName, snapB.FullName);
            Assert.NotEqual(snapA.DocumentIdentity, snapB.DocumentIdentity);

            // Modify A -> Saved=false -> Save -> Saved=true
            AddPptSlideWithTitle(presA!, "Second Slide Modified");
            await Task.Delay(150);
            DocumentQueryResult dirtyRes = await queryService.QueryDocumentAsync(snapA.TopLevelWindowHandle);
            Assert.Equal(DocumentQueryStatus.Ok, dirtyRes.Status);
            Assert.False(dirtyRes.Snapshot!.IsSaved);

            Invoke(presA!, "Save");
            await Task.Delay(300);
            DocumentQueryResult savedRes = await queryService.QueryDocumentAsync(snapA.TopLevelWindowHandle);
            Assert.Equal(DocumentQueryStatus.Ok, savedRes.Status);
            Assert.True(savedRes.Snapshot!.IsSaved);

            // Copy & paste verification
            var swCopy = Stopwatch.StartNew();
            ClipboardCopyResult copyA = clipboardService.CopyFileToClipboard(snapA.FullName);
            swCopy.Stop();
            Assert.True(copyA.IsSuccess, copyA.Message);
            Assert.True(swCopy.ElapsedMilliseconds < 200, $"PPT copy took {swCopy.ElapsedMilliseconds}ms");

            string[]? clipA = clipboardService.TryReadFileDropListFromClipboard();
            Assert.NotNull(clipA);
            Assert.Single(clipA!);
            Assert.True(LocalPathValidator.PathsEqual(clipA![0], fileA));
            Assert.Equal(1, clipboardService.TryReadPreferredDropEffect());

            string pastedA = Path.Combine(pasteDir, "pasted_A.pptx");
            File.Copy(clipA[0], pastedA, true);
            Assert.Equal(ReadAllBytesShared(fileA), ReadAllBytesShared(pastedA));

            // Copy B & confirm distinct content
            ClipboardCopyResult copyB = clipboardService.CopyFileToClipboard(snapB.FullName);
            Assert.True(copyB.IsSuccess, copyB.Message);
            string[]? clipB = clipboardService.TryReadFileDropListFromClipboard();
            Assert.NotNull(clipB);
            Assert.True(LocalPathValidator.PathsEqual(clipB![0], fileB));
            string pastedB = Path.Combine(pasteDir, "pasted_B.pptx");
            File.Copy(clipB[0], pastedB, true);
            Assert.Equal(ReadAllBytesShared(fileB), ReadAllBytesShared(pastedB));
            Assert.NotEqual(ReadAllBytesShared(pastedA), ReadAllBytesShared(pastedB));
        }
        finally
        {
            TryClosePresentation(presUnsaved);
            TryClosePresentation(presB);
            TryClosePresentation(presA);
            ComHelper.SafeReleaseComObject(presUnsaved);
            ComHelper.SafeReleaseComObject(presB);
            ComHelper.SafeReleaseComObject(presA);
            ComHelper.SafeReleaseComObject(presentations);

            if (pptApp is not null)
            {
                try { Invoke(pptApp, "Quit"); } catch { }
                ComHelper.SafeReleaseComObject(pptApp);
            }

            GC.Collect();
            GC.WaitForPendingFinalizers();
            await Task.Delay(700);

            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
        }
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

    private static void AddPptSlideWithTitle(object pres, string titleText)
    {
        object? slides = null;
        object? slide = null;
        object? shapes = null;
        object? title = null;
        object? textFrame = null;
        object? textRange = null;
        try
        {
            slides = GetProp(pres, "Slides");
            int count = Convert.ToInt32(GetProp(slides!, "Count"));
            slide = Invoke(slides!, "Add", count + 1, 1); // ppLayoutTitle = 1
            shapes = GetProp(slide!, "Shapes");
            title = GetProp(shapes!, "Title");
            if (title is not null)
            {
                textFrame = GetProp(title, "TextFrame");
                textRange = GetProp(textFrame!, "TextRange");
                SetProp(textRange!, "Text", titleText);
            }
        }
        finally
        {
            ComHelper.SafeReleaseComObject(textRange);
            ComHelper.SafeReleaseComObject(textFrame);
            ComHelper.SafeReleaseComObject(title);
            ComHelper.SafeReleaseComObject(shapes);
            ComHelper.SafeReleaseComObject(slide);
            ComHelper.SafeReleaseComObject(slides);
        }
    }

    private static void TryCloseWorkbook(object? wb)
    {
        if (wb is null) return;
        try { Invoke(wb, "Close", false); } catch { }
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

    private static List<nint> FindTopLevelWindowsByClass(string className)
    {
        var result = new List<nint>();
        EnumWindows((hwnd, _) =>
        {
            if (Win32WindowHelper.IsWindowVisibleHandle(hwnd) &&
                string.Equals(Win32WindowHelper.GetWindowClassName(hwnd), className, StringComparison.OrdinalIgnoreCase))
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
