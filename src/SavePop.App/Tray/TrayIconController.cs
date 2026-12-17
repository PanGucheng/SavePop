using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SavePop.Core.Services;

namespace SavePop.App.Tray;

/// <summary>
/// System tray controller using native Win32 TrackPopupMenuEx so the context menu
/// renders with Windows 11's native Fluent rounded style, spacing, separators, and
/// Light/Dark theme support instead of legacy WinForms ToolStrip styling.
/// </summary>
public sealed class TrayIconController : IDisposable
{
    private const uint MF_STRING = 0x00000000;
    private const uint MF_GRAYED = 0x00000001;
    private const uint MF_CHECKED = 0x00000008;
    private const uint MF_POPUP = 0x00000010;
    private const uint MF_SEPARATOR = 0x00000800;
    private const uint MF_BYCOMMAND = 0x00000000;

    private const uint TPM_RIGHTBUTTON = 0x0002;
    private const uint TPM_NONOTIFY = 0x0080;
    private const uint TPM_RETURNCMD = 0x0100;
    private const uint WM_NULL = 0x0000;

    private const uint CMD_TOGGLE_POPUP = 1001;
    private const uint CMD_TOGGLE_CTRLC = 1002;
    private const uint CMD_TOGGLE_CTRLC_OVERRIDE = 1003;
    private const uint CMD_TOGGLE_COMPACT = 1004;
    private const uint CMD_TOGGLE_AUTOSTART = 1005;
    private const uint CMD_ABOUT = 1006;
    private const uint CMD_EXIT = 1007;

    private const uint CMD_ANIM_RINGSWEEP = 2001;
    private const uint CMD_ANIM_SCALEFADE = 2002;
    private const uint CMD_ANIM_NONE = 2003;

    private const uint CMD_DUR_BASE = 3000; // 3002, 3003, 3005, 3010

    private readonly NotifyIcon _notifyIcon;
    private readonly nint _menuOwnerHwnd;
    private Icon? _loadedIcon;
    private bool _disposed;

    private bool _popupEnabled;
    private bool _ctrlCCopyEnabled;
    private bool _ctrlCOverrideSelection;
    private bool _compactIconMode;
    private CopyFeedbackAnimationMode _copyFeedbackAnimation;
    private int _displayDurationSeconds;
    private bool _autoStartEnabled;

    public event Action<bool>? PopupEnabledChanged;
    public event Action<bool>? CtrlCCopyEnabledChanged;
    public event Action<bool>? CtrlCOverrideSelectionChanged;
    public event Action<bool>? CompactIconModeChanged;
    public event Action<CopyFeedbackAnimationMode>? CopyFeedbackAnimationChanged;
    public event Action<int>? DisplayDurationChanged;
    public event Action<bool>? AutoStartChanged;
    public event Action? AboutRequested;
    public event Action? ExitRequested;

    public TrayIconController(AppSettings initialSettings, bool actualAutoStartState)
    {
        EnableNativeWin11MenuTheme();

        _popupEnabled = initialSettings.PopupEnabled;
        _ctrlCCopyEnabled = initialSettings.CtrlCCopyEnabled;
        _ctrlCOverrideSelection = initialSettings.CtrlCOverrideSelection;
        _compactIconMode = initialSettings.CompactIconMode;
        _copyFeedbackAnimation = initialSettings.CopyFeedbackAnimation;
        _displayDurationSeconds = initialSettings.DisplayDurationSeconds;
        _autoStartEnabled = actualAutoStartState;

        // Hidden top-level owner window required by Win32 TrackPopupMenuEx so clicking outside dismisses cleanly
        _menuOwnerHwnd = CreateWindowExW(
            0,
            "STATIC",
            "SavePopTrayMenuOwner",
            0,
            0, 0, 0, 0,
            0,
            0,
            0,
            0);

        _loadedIcon = LoadEmbeddedIcon();
        _notifyIcon = new NotifyIcon
        {
            Icon = _loadedIcon ?? SystemIcons.Application,
            Visible = true
        };
        _notifyIcon.MouseUp += NotifyIcon_MouseUp;

        UpdateTooltip(_popupEnabled);
    }

    public void SyncAutoStartCheck(bool isEnabled)
    {
        _autoStartEnabled = isEnabled;
    }

    private void NotifyIcon_MouseUp(object? sender, MouseEventArgs e)
    {
        if (_disposed || e.Button != MouseButtons.Right)
        {
            return;
        }

        ShowNativeContextMenu();
    }

    private void ShowNativeContextMenu()
    {
        nint rootMenu = CreatePopupMenu();
        if (rootMenu == 0)
        {
            return;
        }

        nint animSubMenu = CreatePopupMenu();
        nint durationSubMenu = CreatePopupMenu();

        try
        {
            // Group 1: Core behavior switches
            AppendMenuW(rootMenu, MF_STRING | (_popupEnabled ? MF_CHECKED : 0), CMD_TOGGLE_POPUP, "启用保存弹窗");
            AppendMenuW(rootMenu, MF_STRING | (_ctrlCCopyEnabled ? MF_CHECKED : 0), CMD_TOGGLE_CTRLC, "弹窗时 Ctrl+C 复制");

            uint overrideFlags = MF_STRING
                | (_ctrlCOverrideSelection ? MF_CHECKED : 0)
                | (_ctrlCCopyEnabled ? 0 : MF_GRAYED);
            AppendMenuW(rootMenu, overrideFlags, CMD_TOGGLE_CTRLC_OVERRIDE, "有选区时 Ctrl+C 也复制文件");

            AppendMenuW(rootMenu, MF_SEPARATOR, 0, null);

            // Group 2: Popup appearance & timing
            AppendMenuW(rootMenu, MF_STRING | (_compactIconMode ? MF_CHECKED : 0), CMD_TOGGLE_COMPACT, "小图标模式");

            if (animSubMenu != 0)
            {
                AppendMenuW(animSubMenu, MF_STRING, CMD_ANIM_RINGSWEEP, "轻环绘勾");
                AppendMenuW(animSubMenu, MF_STRING, CMD_ANIM_SCALEFADE, "轻盈浮现");
                AppendMenuW(animSubMenu, MF_STRING, CMD_ANIM_NONE, "关闭");

                uint activeAnimCmd = _copyFeedbackAnimation switch
                {
                    CopyFeedbackAnimationMode.ScaleFade => CMD_ANIM_SCALEFADE,
                    CopyFeedbackAnimationMode.None => CMD_ANIM_NONE,
                    _ => CMD_ANIM_RINGSWEEP
                };
                CheckMenuRadioItem(animSubMenu, CMD_ANIM_RINGSWEEP, CMD_ANIM_NONE, activeAnimCmd, MF_BYCOMMAND);
                AppendMenuW(rootMenu, MF_POPUP, (nuint)animSubMenu, "复制反馈动画");
            }

            if (durationSubMenu != 0)
            {
                uint firstDurCmd = CMD_DUR_BASE + (uint)AppSettings.AllowedDurationsSeconds[0];
                uint lastDurCmd = CMD_DUR_BASE + (uint)AppSettings.AllowedDurationsSeconds[^1];
                foreach (int sec in AppSettings.AllowedDurationsSeconds)
                {
                    AppendMenuW(durationSubMenu, MF_STRING, CMD_DUR_BASE + (uint)sec, $"{sec} 秒");
                }

                CheckMenuRadioItem(durationSubMenu, firstDurCmd, lastDurCmd, CMD_DUR_BASE + (uint)_displayDurationSeconds, MF_BYCOMMAND);
                AppendMenuW(rootMenu, MF_POPUP, (nuint)durationSubMenu, "显示时长");
            }

            AppendMenuW(rootMenu, MF_SEPARATOR, 0, null);

            // Group 3: System & About
            AppendMenuW(rootMenu, MF_STRING | (_autoStartEnabled ? MF_CHECKED : 0), CMD_TOGGLE_AUTOSTART, "开机自动启动");
            AppendMenuW(rootMenu, MF_STRING, CMD_ABOUT, "关于 SavePop");

            AppendMenuW(rootMenu, MF_SEPARATOR, 0, null);

            // Group 4: Exit
            AppendMenuW(rootMenu, MF_STRING, CMD_EXIT, "退出");

            if (_menuOwnerHwnd != 0)
            {
                SetForegroundWindow(_menuOwnerHwnd);
            }

            GetCursorPos(out POINT pt);
            uint cmd = TrackPopupMenuEx(
                rootMenu,
                TPM_RETURNCMD | TPM_RIGHTBUTTON | TPM_NONOTIFY,
                pt.X,
                pt.Y,
                _menuOwnerHwnd,
                0);

            if (_menuOwnerHwnd != 0)
            {
                PostMessageW(_menuOwnerHwnd, WM_NULL, 0, 0);
            }

            if (cmd != 0)
            {
                HandleMenuCommand(cmd);
            }
        }
        finally
        {
            // Destroying rootMenu automatically destroys attached submenus
            DestroyMenu(rootMenu);
        }
    }

    private void HandleMenuCommand(uint cmd)
    {
        switch (cmd)
        {
            case CMD_TOGGLE_POPUP:
                _popupEnabled = !_popupEnabled;
                UpdateTooltip(_popupEnabled);
                PopupEnabledChanged?.Invoke(_popupEnabled);
                break;

            case CMD_TOGGLE_CTRLC:
                _ctrlCCopyEnabled = !_ctrlCCopyEnabled;
                CtrlCCopyEnabledChanged?.Invoke(_ctrlCCopyEnabled);
                break;

            case CMD_TOGGLE_CTRLC_OVERRIDE:
                _ctrlCOverrideSelection = !_ctrlCOverrideSelection;
                CtrlCOverrideSelectionChanged?.Invoke(_ctrlCOverrideSelection);
                break;

            case CMD_TOGGLE_COMPACT:
                _compactIconMode = !_compactIconMode;
                CompactIconModeChanged?.Invoke(_compactIconMode);
                break;

            case CMD_ANIM_RINGSWEEP:
                _copyFeedbackAnimation = CopyFeedbackAnimationMode.RingSweep;
                CopyFeedbackAnimationChanged?.Invoke(_copyFeedbackAnimation);
                break;

            case CMD_ANIM_SCALEFADE:
                _copyFeedbackAnimation = CopyFeedbackAnimationMode.ScaleFade;
                CopyFeedbackAnimationChanged?.Invoke(_copyFeedbackAnimation);
                break;

            case CMD_ANIM_NONE:
                _copyFeedbackAnimation = CopyFeedbackAnimationMode.None;
                CopyFeedbackAnimationChanged?.Invoke(_copyFeedbackAnimation);
                break;

            case CMD_TOGGLE_AUTOSTART:
                _autoStartEnabled = !_autoStartEnabled;
                AutoStartChanged?.Invoke(_autoStartEnabled);
                break;

            case CMD_ABOUT:
                AboutRequested?.Invoke();
                break;

            case CMD_EXIT:
                ExitRequested?.Invoke();
                break;

            default:
                if (cmd > CMD_DUR_BASE && cmd <= CMD_DUR_BASE + 60)
                {
                    int seconds = (int)(cmd - CMD_DUR_BASE);
                    if (AppSettings.AllowedDurationsSeconds.Contains(seconds))
                    {
                        _displayDurationSeconds = seconds;
                        DisplayDurationChanged?.Invoke(seconds);
                    }
                }
                break;
        }
    }

    private void UpdateTooltip(bool enabled)
    {
        _notifyIcon.Text = enabled ? "SavePop - 保存后快速复制文件" : "SavePop（已暂停）";
    }

    private static void EnableNativeWin11MenuTheme()
    {
        try
        {
            // AllowDark = 1 enables native Windows 11 Light/Dark themed Win32 popup menus
            _ = SetPreferredAppMode(1);
            FlushMenuThemes();
        }
        catch
        {
            // Ignore on older Windows versions without these uxtheme exports
        }
    }

    private static Icon? LoadEmbeddedIcon()
    {
        try
        {
            using Stream? stream = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("SavePop.App.savepop.ico");
            if (stream is not null)
            {
                return new Icon(stream);
            }
        }
        catch
        {
            // Fallback to default system icon
        }

        return null;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        try
        {
            _notifyIcon.MouseUp -= NotifyIcon_MouseUp;
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
        }
        catch
        {
            // Ignore cleanup errors
        }

        if (_menuOwnerHwnd != 0)
        {
            DestroyWindow(_menuOwnerHwnd);
        }

        _loadedIcon?.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern nint CreatePopupMenu();

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(nint hMenu);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenuW(nint hMenu, uint uFlags, nuint uIDNewItem, string? lpNewItem);

    [DllImport("user32.dll")]
    private static extern bool CheckMenuRadioItem(nint hMenu, uint first, uint last, uint check, uint flags);

    [DllImport("user32.dll")]
    private static extern uint TrackPopupMenuEx(nint hMenu, uint uFlags, int x, int y, nint hwnd, nint lptpm);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint hWnd);

    [DllImport("user32.dll")]
    private static extern bool PostMessageW(nint hWnd, uint msg, nuint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWindowExW(
        uint dwExStyle,
        string lpClassName,
        string lpWindowName,
        uint dwStyle,
        int x, int y, int nWidth, int nHeight,
        nint hWndParent,
        nint hMenu,
        nint hInstance,
        nint lpParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(nint hWnd);

    [DllImport("uxtheme.dll", EntryPoint = "#135")]
    private static extern int SetPreferredAppMode(int preferredAppMode);

    [DllImport("uxtheme.dll", EntryPoint = "#136")]
    private static extern void FlushMenuThemes();
}
