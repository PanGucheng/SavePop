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
public class OfficeWordP1IntegrationTests
{
    [Fact]
    public async Task Word_MultiWindow_SameFileName_UnsavedDoc_And_ClipboardCopy_ShouldSucceed()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"SavePop_P1_Word_{Guid.NewGuid():N}");
        string dirA = Path.Combine(tempRoot, "中文 目录 A");
        string dirB = Path.Combine(tempRoot, "中文 目录 B");
        string pasteDir = Path.Combine(tempRoot, "粘贴 验证");
        Directory.CreateDirectory(dirA);
        Directory.CreateDirectory(dirB);
        Directory.CreateDirectory(pasteDir);

        string fileA = Path.Combine(dirA, "同名 报告.docx");
        string fileB = Path.Combine(dirB, "同名 报告.docx");

        object? wordApp = null;
        object? docs = null;
        object? docA = null;
        object? docB = null;
        object? docUnsaved = null;

        try
        {
            Type? wordType = Type.GetTypeFromProgID("Word.Application");
            Assert.NotNull(wordType);

            wordApp = Activator.CreateInstance(wordType!);
            Assert.NotNull(wordApp);
            SetProp(wordApp!, "Visible", true);
            SetProp(wordApp!, "DisplayAlerts", 0); // wdAlertsNone

            docs = GetProp(wordApp!, "Documents");
            Assert.NotNull(docs);

            // Create and save Document A
            docA = Invoke(docs!, "Add");
            SetDocText(docA!, "SavePop P1 Test Content - Directory A - 123456");
            Invoke(docA!, "SaveAs2", fileA);

            // Create and save Document B with the EXACT same filename in a different directory
            docB = Invoke(docs!, "Add");
            SetDocText(docB!, "SavePop P1 Test Content - Directory B - 987654");
            Invoke(docB!, "SaveAs2", fileB);

            // Create an unsaved Document C
            docUnsaved = Invoke(docs!, "Add");
            SetDocText(docUnsaved!, "Unsaved draft");

            // Give Word windows a brief moment to settle
            await Task.Delay(500);

            // Enumerate all visible OpusApp top-level windows
            List<nint> opusWindows = FindTopLevelWindowsByClass("OpusApp");
            Assert.True(opusWindows.Count >= 3, $"Expected at least 3 OpusApp windows, found {opusWindows.Count}");

            using var queryService = new OfficeDocumentQueryService([new WordDocumentAdapter()]);
            var clipboardService = new Win32FileClipboardService();

            var snapshots = new List<DocumentSnapshot>();
            var swQuery = Stopwatch.StartNew();
            foreach (nint hwnd in opusWindows)
            {
                Assert.True(queryService.IsSupportedWindow(hwnd));
                DocumentQueryResult res = await queryService.QueryDocumentAsync(hwnd);
                if (res.Status == DocumentQueryStatus.Ok && res.Snapshot is not null)
                {
                    snapshots.Add(res.Snapshot);
                }
            }
            swQuery.Stop();

            DocumentSnapshot? snapA = snapshots.FirstOrDefault(s => LocalPathValidator.PathsEqual(s.FullName, fileA));
            DocumentSnapshot? snapB = snapshots.FirstOrDefault(s => LocalPathValidator.PathsEqual(s.FullName, fileB));
            DocumentSnapshot? snapUnsaved = snapshots.FirstOrDefault(s => !s.IsLocalFile && string.IsNullOrEmpty(s.DirectoryPath));

            Assert.NotNull(snapA);
            Assert.NotNull(snapB);
            Assert.NotNull(snapUnsaved);

            Assert.Equal(OfficeAppKind.Word, snapA!.AppKind);
            Assert.True(snapA.IsSaved);
            Assert.False(snapA.IsBackgroundSaving);
            Assert.True(snapA.IsLocalFile);

            Assert.Equal(OfficeAppKind.Word, snapB!.AppKind);
            Assert.True(snapB.IsSaved);
            Assert.False(snapB.IsBackgroundSaving);
            Assert.True(snapB.IsLocalFile);

            // Same filename in different folders must have distinct HWNDs, FullNames, and COM identities
            Assert.NotEqual(snapA.TopLevelWindowHandle, snapB.TopLevelWindowHandle);
            Assert.NotEqual(snapA.FullName, snapB.FullName);
            Assert.NotEqual(snapA.DocumentIdentity, snapB.DocumentIdentity);

            // Modify Doc A -> verify Saved becomes false, then save -> verify Saved becomes true
            SetDocText(docA!, "SavePop P1 Test Content - Directory A - Modified!");
            await Task.Delay(150);
            DocumentQueryResult dirtyRes = await queryService.QueryDocumentAsync(snapA.TopLevelWindowHandle);
            Assert.Equal(DocumentQueryStatus.Ok, dirtyRes.Status);
            Assert.False(dirtyRes.Snapshot!.IsSaved);

            Invoke(docA!, "Save");
            await Task.Delay(250);
            DocumentQueryResult savedRes = await queryService.QueryDocumentAsync(snapA.TopLevelWindowHandle);
            Assert.Equal(DocumentQueryStatus.Ok, savedRes.Status);
            Assert.True(savedRes.Snapshot!.IsSaved);
            Assert.Equal(snapA.DocumentIdentity, savedRes.Snapshot.DocumentIdentity);

            // Verify CF_HDROP clipboard copy for File A
            var swCopy = Stopwatch.StartNew();
            ClipboardCopyResult copyA = clipboardService.CopyFileToClipboard(snapA.FullName);
            swCopy.Stop();
            Assert.True(copyA.IsSuccess, copyA.Message);
            Assert.True(swCopy.ElapsedMilliseconds < 200, $"Copy latency {swCopy.ElapsedMilliseconds}ms exceeded 200ms");

            string[]? clipFilesA = clipboardService.TryReadFileDropListFromClipboard();
            int? dropEffectA = clipboardService.TryReadPreferredDropEffect();
            Assert.NotNull(clipFilesA);
            Assert.Single(clipFilesA!);
            Assert.True(LocalPathValidator.PathsEqual(clipFilesA![0], fileA));
            Assert.Equal(1, dropEffectA); // DROPEFFECT_COPY

            // Simulate paste from clipboard & verify byte-identical content
            string pastedA = Path.Combine(pasteDir, "pasted_A.docx");
            File.Copy(clipFilesA[0], pastedA, true);
            Assert.Equal(ReadAllBytesShared(fileA), ReadAllBytesShared(pastedA));

            // Verify CF_HDROP clipboard copy for File B (same filename, different directory)
            ClipboardCopyResult copyB = clipboardService.CopyFileToClipboard(snapB.FullName);
            Assert.True(copyB.IsSuccess, copyB.Message);
            string[]? clipFilesB = clipboardService.TryReadFileDropListFromClipboard();
            Assert.NotNull(clipFilesB);
            Assert.Single(clipFilesB!);
            Assert.True(LocalPathValidator.PathsEqual(clipFilesB![0], fileB));

            string pastedB = Path.Combine(pasteDir, "pasted_B.docx");
            File.Copy(clipFilesB[0], pastedB, true);
            Assert.Equal(ReadAllBytesShared(fileB), ReadAllBytesShared(pastedB));
            Assert.NotEqual(ReadAllBytesShared(pastedA), ReadAllBytesShared(pastedB));
        }
        finally
        {
            TryCloseDoc(docUnsaved);
            TryCloseDoc(docB);
            TryCloseDoc(docA);
            ComHelper.SafeReleaseComObject(docUnsaved);
            ComHelper.SafeReleaseComObject(docB);
            ComHelper.SafeReleaseComObject(docA);
            ComHelper.SafeReleaseComObject(docs);

            if (wordApp is not null)
            {
                try { Invoke(wordApp, "Quit", false); }
                catch
                {
                    try { Invoke(wordApp, "Quit"); } catch { }
                }
                ComHelper.SafeReleaseComObject(wordApp);
            }

            GC.Collect();
            GC.WaitForPendingFinalizers();
            await Task.Delay(500);

            try
            {
                if (Directory.Exists(tempRoot))
                {
                    Directory.Delete(tempRoot, true);
                }
            }
            catch
            {
                // Ignore temp cleanup race
            }
        }
    }

    private static void SetDocText(object doc, string text)
    {
        object? content = null;
        try
        {
            content = GetProp(doc, "Content");
            if (content is not null)
            {
                SetProp(content, "Text", text);
            }
        }
        finally
        {
            ComHelper.SafeReleaseComObject(content);
        }
    }

    private static byte[] ReadAllBytesShared(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var ms = new MemoryStream();
        fs.CopyTo(ms);
        return ms.ToArray();
    }

    private static void TryCloseDoc(object? doc)
    {
        if (doc is null) return;
        try { Invoke(doc, "Close", false); } catch { }
    }

    private static object? GetProp(object target, string name) =>
        target.GetType().InvokeMember(name, BindingFlags.GetProperty, null, target, null);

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
