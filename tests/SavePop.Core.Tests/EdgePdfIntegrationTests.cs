using System.Diagnostics;
using System.IO;
using System.Text;
using SavePop.Adapters.Office;
using SavePop.Core.Models;
using SavePop.Core.Services;

namespace SavePop.Core.Tests;

[Collection("ClipboardExclusive")]
[Trait("Category", "EdgeIntegration")]
public class EdgePdfIntegrationTests
{
    private const string MinimalPdf =
        "%PDF-1.4\n" +
        "1 0 obj << /Type /Catalog /Pages 2 0 R >> endobj\n" +
        "2 0 obj << /Type /Pages /Kids [3 0 R] /Count 1 >> endobj\n" +
        "3 0 obj << /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] >> endobj\n" +
        "xref\n0 4\n0000000000 65535 f \n0000000009 00000 n \n0000000058 00000 n \n0000000115 00000 n \n" +
        "trailer << /Size 4 /Root 1 0 R >>\nstartxref\n190\n%%EOF\n";

    [Fact]
    public async Task Edge_LocalPdfChineseSpacePath_QueryAndClipboardCopy_ShouldSucceed()
    {
        string? edgeExe = FindEdgeExe();
        Assert.NotNull(edgeExe);

        string tempRoot = Path.Combine(Path.GetTempPath(), $"SavePop_EdgeInt_{Guid.NewGuid():N}");
        string pdfDir = Path.Combine(tempRoot, "中文 目录");
        string pasteDir = Path.Combine(tempRoot, "粘贴 验证");
        string profileDir = Path.Combine(tempRoot, "edge_profile");
        Directory.CreateDirectory(pdfDir);
        Directory.CreateDirectory(pasteDir);
        Directory.CreateDirectory(profileDir);

        string pdfPath = Path.Combine(pdfDir, "测试 样本.pdf");
        await File.WriteAllTextAsync(pdfPath, MinimalPdf, Encoding.ASCII);

        var startedPids = new HashSet<int>();
        try
        {
            string fileUri = new Uri(pdfPath).AbsoluteUri;
            var psi = new ProcessStartInfo
            {
                FileName = edgeExe!,
                Arguments = $"--user-data-dir=\"{profileDir}\" --no-first-run --no-default-browser-check --disable-extensions --new-window \"{fileUri}\"",
                UseShellExecute = false
            };

            using Process? launcher = Process.Start(psi);
            if (launcher is not null)
            {
                startedPids.Add(launcher.Id);
            }

            nint edgeHwnd = 0;
            for (int i = 0; i < 40; i++)
            {
                await Task.Delay(250);
                foreach (Process p in Process.GetProcessesByName("msedge"))
                {
                    try
                    {
                        if (p.MainWindowHandle != 0 && p.MainWindowTitle.Contains("测试 样本", StringComparison.Ordinal))
                        {
                            edgeHwnd = p.MainWindowHandle;
                            startedPids.Add(p.Id);
                            break;
                        }
                    }
                    catch { }
                    finally { p.Dispose(); }
                }

                if (edgeHwnd != 0) break;
            }

            Assert.NotEqual(0, edgeHwnd);
            await Task.Delay(1000);

            using var queryService = new OfficeDocumentQueryService([new EdgePdfDocumentAdapter()]);
            var clipboardService = new Win32FileClipboardService();

            Assert.True(queryService.IsSupportedWindow(edgeHwnd));

            var swQuery = Stopwatch.StartNew();
            DocumentQueryResult res = await queryService.QueryDocumentAsync(edgeHwnd);
            swQuery.Stop();

            Assert.Equal(DocumentQueryStatus.Ok, res.Status);
            Assert.NotNull(res.Snapshot);
            Assert.Equal(OfficeAppKind.EdgePdf, res.Snapshot!.AppKind);
            Assert.True(res.Snapshot.IsLocalFile);
            Assert.True(LocalPathValidator.PathsEqual(res.Snapshot.FullName, pdfPath),
                $"Expected {pdfPath}, got {res.Snapshot.FullName}");
            Assert.DoesNotContain("~", res.Snapshot.FullName);

            var swCopy = Stopwatch.StartNew();
            ClipboardCopyResult copy = clipboardService.CopyFileToClipboard(res.Snapshot.FullName);
            swCopy.Stop();

            Assert.True(copy.IsSuccess, copy.Message);
            Assert.True(swCopy.ElapsedMilliseconds < 200, $"Copy took {swCopy.ElapsedMilliseconds}ms");

            string[]? files = clipboardService.TryReadFileDropListFromClipboard();
            Assert.NotNull(files);
            Assert.Single(files!);
            Assert.True(LocalPathValidator.PathsEqual(files![0], pdfPath));
            Assert.Equal(1, clipboardService.TryReadPreferredDropEffect());

            string pasted = Path.Combine(pasteDir, "pasted.pdf");
            File.Copy(files[0], pasted, true);
            Assert.Equal(await File.ReadAllBytesAsync(pdfPath), await File.ReadAllBytesAsync(pasted));
        }
        finally
        {
            foreach (int pid in startedPids)
            {
                try
                {
                    using Process p = Process.GetProcessById(pid);
                    p.Kill(entireProcessTree: true);
                }
                catch { }
            }

            await Task.Delay(700);
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
        }
    }

    private static string? FindEdgeExe()
    {
        string[] candidates =
        [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Microsoft\Edge\Application\msedge.exe")
        ];

        return candidates.FirstOrDefault(File.Exists);
    }
}
