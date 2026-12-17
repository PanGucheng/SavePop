using System.Runtime.InteropServices;
using SavePop.Core.Compat;

namespace SavePop.App.UI;

public readonly record struct PopupPhysicalPlacement(
    int WindowLeftPx,
    int WindowTopPx,
    double ScaleFactor);

public static class PopupPositioner
{
    private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;
    private const int MDT_EFFECTIVE_DPI = 0;

    /// <summary>
    /// Computes physical pixel placement so the visual card (excluding transparent shadow margin)
    /// appears at cursor + (offsetDip, offsetDip), flipping cleanly inside the active monitor's
    /// working area across multi-monitor and mixed-DPI setups.
    /// </summary>
    public static PopupPhysicalPlacement ComputePlacementNearCursor(
        double cardWidthDip,
        double cardHeightDip,
        double shadowMarginDip,
        double offsetDip = 16.0)
    {
        if (!GetCursorPos(out POINT cursor))
        {
            cursor = new POINT { X = 100, Y = 100 };
        }

        nint monitor = MonitorFromPoint(cursor, MONITOR_DEFAULTTONEAREST);
        RECT workArea = new() { Left = 0, Top = 0, Right = 1920, Bottom = 1040 };
        double scale = 1.0;

        if (monitor != 0)
        {
            var mi = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
            if (GetMonitorInfoW(monitor, ref mi))
            {
                workArea = mi.rcWork;
            }

            try
            {
                if (GetDpiForMonitor(monitor, MDT_EFFECTIVE_DPI, out uint dpiX, out _) == 0 && dpiX > 0)
                {
                    scale = dpiX / 96.0;
                }
            }
            catch
            {
                scale = 1.0;
            }
        }

        int cardW = (int)Math.Round(cardWidthDip * scale);
        int cardH = (int)Math.Round(cardHeightDip * scale);
        int offset = (int)Math.Round(offsetDip * scale);
        int shadow = (int)Math.Round(shadowMarginDip * scale);
        int edgePad = (int)Math.Round(6 * scale);

        // Preferred position: bottom-right of cursor by 16 DIP
        int cardLeft = cursor.X + offset;
        int cardTop = cursor.Y + offset;

        // Flip to left of cursor if overflowing right edge of monitor work area
        if (cardLeft + cardW + edgePad > workArea.Right)
        {
            cardLeft = cursor.X - offset - cardW;
        }

        // Flip above cursor if overflowing bottom edge of monitor work area
        if (cardTop + cardH + edgePad > workArea.Bottom)
        {
            cardTop = cursor.Y - offset - cardH;
        }

        // Clamp strictly within work area
        cardLeft = RuntimeCompat.Clamp(cardLeft, workArea.Left + edgePad, Math.Max(workArea.Left + edgePad, workArea.Right - cardW - edgePad));
        cardTop = RuntimeCompat.Clamp(cardTop, workArea.Top + edgePad, Math.Max(workArea.Top + edgePad, workArea.Bottom - cardH - edgePad));

        return new PopupPhysicalPlacement(
            WindowLeftPx: cardLeft - shadow,
            WindowTopPx: cardTop - shadow,
            ScaleFactor: scale);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public uint cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(POINT pt, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfoW(nint hMonitor, ref MONITORINFO lpmi);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(nint hmonitor, int dpiType, out uint dpiX, out uint dpiY);
}
