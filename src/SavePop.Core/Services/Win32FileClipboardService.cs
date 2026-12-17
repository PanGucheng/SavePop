using System.Runtime.InteropServices;
using System.Text;
using SavePop.Core.Interfaces;
using SavePop.Core.Localization;
using SavePop.Core.Models;

namespace SavePop.Core.Services;

public sealed class Win32FileClipboardService : IFileClipboardService
{
    private const uint CF_HDROP = 15;
    private const uint GMEM_MOVEABLE = 0x0002;
    private const uint GMEM_ZEROINIT = 0x0040;
    private const uint GHND = GMEM_MOVEABLE | GMEM_ZEROINIT;
    private const int DROPEFFECT_COPY = 1;

    private static readonly int[] DefaultRetryDelaysMs = [20, 30, 40, 50, 60, 75, 90, 110];
    private readonly int[] _retryDelaysMs;

    public Win32FileClipboardService(int[]? retryDelaysMs = null)
    {
        _retryDelaysMs = retryDelaysMs ?? DefaultRetryDelaysMs;
    }

    public ClipboardCopyResult CopyFileToClipboard(string filePath)
    {
        LocalFileCheckResult fileCheck = LocalPathValidator.CheckFileReadable(filePath);
        if (fileCheck.Status == LocalFileCheckStatus.InvalidPath)
        {
            return new ClipboardCopyResult(ClipboardCopyStatus.InvalidPath, AppStrings.MsgInvalidPath);
        }

        if (fileCheck.Status == LocalFileCheckStatus.NotFound)
        {
            return new ClipboardCopyResult(ClipboardCopyStatus.FileNotFound, AppStrings.MsgFileMissing);
        }

        if (fileCheck.Status != LocalFileCheckStatus.Readable || fileCheck.NormalizedPath is null)
        {
            return new ClipboardCopyResult(ClipboardCopyStatus.FileUnreadable, AppStrings.MsgFileUnreadable);
        }

        string normalizedPath = fileCheck.NormalizedPath;

        bool opened = TryOpenClipboardWithRetry();
        if (!opened)
        {
            return new ClipboardCopyResult(ClipboardCopyStatus.Busy, AppStrings.MsgClipboardBusy);
        }

        try
        {
            if (!EmptyClipboard())
            {
                return new ClipboardCopyResult(ClipboardCopyStatus.Error, AppStrings.MsgClipboardError);
            }

            nint hDrop = BuildHDropGlobalMemory(normalizedPath);
            if (hDrop == 0)
            {
                return new ClipboardCopyResult(ClipboardCopyStatus.Error, AppStrings.MsgClipboardError);
            }

            if (SetClipboardData(CF_HDROP, hDrop) == 0)
            {
                GlobalFree(hDrop);
                return new ClipboardCopyResult(ClipboardCopyStatus.Error, AppStrings.MsgClipboardError);
            }

            // Set Preferred DropEffect = DROPEFFECT_COPY (same as Explorer Ctrl+C)
            uint dropEffectFormat = RegisterClipboardFormatW("Preferred DropEffect");
            if (dropEffectFormat != 0)
            {
                nint hEffect = BuildDropEffectGlobalMemory(DROPEFFECT_COPY);
                if (hEffect != 0)
                {
                    if (SetClipboardData(dropEffectFormat, hEffect) == 0)
                    {
                        GlobalFree(hEffect);
                    }
                }
            }

            return new ClipboardCopyResult(ClipboardCopyStatus.Success, AppStrings.Copied);
        }
        finally
        {
            CloseClipboard();
        }
    }

    public string[]? TryReadFileDropListFromClipboard()
    {
        if (!TryOpenClipboardWithRetry())
        {
            return null;
        }

        try
        {
            if (!IsClipboardFormatAvailable(CF_HDROP))
            {
                return null;
            }

            nint hDrop = GetClipboardData(CF_HDROP);
            if (hDrop == 0)
            {
                return null;
            }

            uint count = DragQueryFileW(hDrop, 0xFFFFFFFF, null, 0);
            var files = new string[count];
            for (uint i = 0; i < count; i++)
            {
                uint charLen = DragQueryFileW(hDrop, i, null, 0);
                var sb = new StringBuilder((int)charLen + 1);
                _ = DragQueryFileW(hDrop, i, sb, (uint)sb.Capacity);
                files[i] = sb.ToString();
            }

            return files;
        }
        finally
        {
            CloseClipboard();
        }
    }

    public int? TryReadPreferredDropEffect()
    {
        if (!TryOpenClipboardWithRetry())
        {
            return null;
        }

        try
        {
            uint dropEffectFormat = RegisterClipboardFormatW("Preferred DropEffect");
            if (dropEffectFormat == 0 || !IsClipboardFormatAvailable(dropEffectFormat))
            {
                return null;
            }

            nint hMem = GetClipboardData(dropEffectFormat);
            if (hMem == 0)
            {
                return null;
            }

            nint ptr = GlobalLock(hMem);
            if (ptr == 0)
            {
                return null;
            }

            try
            {
                return Marshal.ReadInt32(ptr);
            }
            finally
            {
                GlobalUnlock(hMem);
            }
        }
        finally
        {
            CloseClipboard();
        }
    }

    private bool TryOpenClipboardWithRetry()
    {
        if (OpenClipboard(0))
        {
            return true;
        }

        foreach (int delayMs in _retryDelaysMs)
        {
            Thread.Sleep(delayMs);
            if (OpenClipboard(0))
            {
                return true;
            }
        }

        return false;
    }

    private static nint BuildHDropGlobalMemory(string filePath)
    {
        // DROPFILES structure is 20 bytes:
        // DWORD pFiles (4) + POINT pt (8) + BOOL fNC (4) + BOOL fWide (4) = 20 bytes
        const int dropFilesHeaderSize = 20;
        byte[] pathBytes = Encoding.Unicode.GetBytes(filePath + "\0\0");
        int totalBytes = dropFilesHeaderSize + pathBytes.Length;

        nint hGlobal = GlobalAlloc(GHND, (nuint)totalBytes);
        if (hGlobal == 0)
        {
            return 0;
        }

        nint ptr = GlobalLock(hGlobal);
        if (ptr == 0)
        {
            GlobalFree(hGlobal);
            return 0;
        }

        try
        {
            var header = new DROPFILES
            {
                pFiles = dropFilesHeaderSize,
                ptX = 0,
                ptY = 0,
                fNC = 0,
                fWide = 1
            };
            Marshal.StructureToPtr(header, ptr, false);
            Marshal.Copy(pathBytes, 0, ptr + dropFilesHeaderSize, pathBytes.Length);
        }
        finally
        {
            GlobalUnlock(hGlobal);
        }

        return hGlobal;
    }

    private static nint BuildDropEffectGlobalMemory(int dropEffect)
    {
        nint hGlobal = GlobalAlloc(GHND, sizeof(int));
        if (hGlobal == 0)
        {
            return 0;
        }

        nint ptr = GlobalLock(hGlobal);
        if (ptr == 0)
        {
            GlobalFree(hGlobal);
            return 0;
        }

        try
        {
            Marshal.WriteInt32(ptr, dropEffect);
        }
        finally
        {
            GlobalUnlock(hGlobal);
        }

        return hGlobal;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DROPFILES
    {
        public int pFiles;
        public int ptX;
        public int ptY;
        public int fNC;
        public int fWide;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(nint hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetClipboardData(uint uFormat, nint hMem);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint GetClipboardData(uint uFormat);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool IsClipboardFormatAvailable(uint format);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint RegisterClipboardFormatW(string lpszFormat);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint GlobalAlloc(uint uFlags, nuint dwBytes);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint GlobalLock(nint hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalUnlock(nint hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint GlobalFree(nint hMem);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint DragQueryFileW(nint hDrop, uint iFile, StringBuilder? lpszFile, uint cch);
}
