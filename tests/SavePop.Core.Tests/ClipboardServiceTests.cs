using System.Runtime.InteropServices;
using SavePop.Core.Models;
using SavePop.Core.Services;

namespace SavePop.Core.Tests;

[CollectionDefinition("ClipboardExclusive", DisableParallelization = true)]
public sealed class ClipboardExclusiveCollection { }

[Collection("ClipboardExclusive")]
public class ClipboardServiceTests
{
    [Fact]
    public void CopyFileToClipboard_WritesHDropAndCopyEffect_ForChineseSpacePath()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"SavePop_Clip_{Guid.NewGuid():N}", "中文 目录");
        Directory.CreateDirectory(tempDir);
        string file = Path.Combine(tempDir, "测试 文件.txt");
        File.WriteAllText(file, "SavePop clipboard test payload");

        try
        {
            var service = new Win32FileClipboardService();
            ClipboardCopyResult result = service.CopyFileToClipboard(file);

            Assert.True(result.IsSuccess, result.Message);
            string[]? files = service.TryReadFileDropListFromClipboard();
            int? effect = service.TryReadPreferredDropEffect();

            Assert.NotNull(files);
            Assert.Single(files!);
            Assert.True(LocalPathValidator.PathsEqual(files![0], file));
            Assert.Equal(1, effect); // DROPEFFECT_COPY
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(tempDir)!, true);
        }
    }

    [Fact]
    public void CopyFileToClipboard_ReturnsFileNotFound_WhenFileDoesNotExist()
    {
        string missing = Path.Combine(Path.GetTempPath(), $"SavePop_NoSuch_{Guid.NewGuid():N}.docx");
        var service = new Win32FileClipboardService();
        ClipboardCopyResult result = service.CopyFileToClipboard(missing);
        Assert.Equal(ClipboardCopyStatus.FileNotFound, result.Status);
    }

    [Fact]
    public void CopyFileToClipboard_RetriesWhenClipboardTemporarilyLocked_AndSucceeds()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"SavePop_Retry_{Guid.NewGuid():N}.txt");
        File.WriteAllText(tempFile, "retry test");

        using var lockedEvent = new ManualResetEventSlim(false);
        using var releaseEvent = new ManualResetEventSlim(false);

        // Hold clipboard from a separate thread with a real window handle
        var lockerThread = new Thread(() =>
        {
            nint hwnd = CreateWindowExW(0, "STATIC", "ClipLock", 0, 0, 0, 0, 0, -3, 0, 0, 0);
            try
            {
                if (hwnd != 0 && OpenClipboard(hwnd))
                {
                    lockedEvent.Set();
                    releaseEvent.Wait(TimeSpan.FromSeconds(3));
                    CloseClipboard();
                }
                else
                {
                    lockedEvent.Set();
                }
            }
            finally
            {
                if (hwnd != 0) DestroyWindow(hwnd);
            }
        });
        lockerThread.SetApartmentState(ApartmentState.STA);
        lockerThread.Start();

        try
        {
            lockedEvent.Wait(TimeSpan.FromSeconds(2));

            // Release after 70ms while service retries
            _ = Task.Run(async () =>
            {
                await Task.Delay(70);
                releaseEvent.Set();
            });

            var service = new Win32FileClipboardService([25, 25, 30, 40, 50, 60]);
            ClipboardCopyResult result = service.CopyFileToClipboard(tempFile);
            Assert.True(result.IsSuccess, result.Message);
        }
        finally
        {
            releaseEvent.Set();
            lockerThread.Join(TimeSpan.FromSeconds(2));
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void CopyFileToClipboard_ReturnsBusy_WhenClipboardStaysLocked()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"SavePop_Busy_{Guid.NewGuid():N}.txt");
        File.WriteAllText(tempFile, "busy test");

        using var lockedEvent = new ManualResetEventSlim(false);
        using var releaseEvent = new ManualResetEventSlim(false);

        var lockerThread = new Thread(() =>
        {
            nint hwnd = CreateWindowExW(0, "STATIC", "ClipLock2", 0, 0, 0, 0, 0, -3, 0, 0, 0);
            try
            {
                if (hwnd != 0 && OpenClipboard(hwnd))
                {
                    lockedEvent.Set();
                    releaseEvent.Wait(TimeSpan.FromSeconds(3));
                    CloseClipboard();
                }
                else
                {
                    lockedEvent.Set();
                }
            }
            finally
            {
                if (hwnd != 0) DestroyWindow(hwnd);
            }
        });
        lockerThread.SetApartmentState(ApartmentState.STA);
        lockerThread.Start();

        try
        {
            lockedEvent.Wait(TimeSpan.FromSeconds(2));

            var service = new Win32FileClipboardService([15, 20, 25]);
            ClipboardCopyResult result = service.CopyFileToClipboard(tempFile);
            Assert.Equal(ClipboardCopyStatus.Busy, result.Status);
        }
        finally
        {
            releaseEvent.Set();
            lockerThread.Join(TimeSpan.FromSeconds(2));
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(nint hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWindowExW(
        uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
        int x, int y, int nWidth, int nHeight, nint hWndParent, nint hMenu, nint hInstance, nint lpParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(nint hWnd);
}
