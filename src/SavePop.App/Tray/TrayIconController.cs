using System.Runtime.InteropServices;
using SavePop.Core.Compat;
using SavePop.Core.Localization;
using SavePop.Core.Services;

namespace SavePop.App.Tray;

/// <summary>
/// Pure native Win32 system tray icon (Shell_NotifyIconW) and Windows 11 native
/// popup context menu (TrackPopupMenuEx). Requires zero WinForms or System.Drawing
/// dependencies and automatically restores the tray icon if Explorer restarts.
/// </summary>
public sealed class TrayIconController : IDisposable
{
    private const uint WM_NULL = 0x0000;
    private const uint WM_RBUTTONUP = 0x0205;
    private const uint WM_CONTEXTMENU = 0x007B;
    private const uint WM_APP = 0x8000;
    private const uint WM_TRAYICON = WM_APP + 1;

    private const uint NIM_ADD = 0x00000000;
    private const uint NIM_MODIFY = 0x00000001;
    private const uint NIM_DELETE = 0x00000002;
    private const uint NIF_MESSAGE = 0x00000001;
    private const uint NIF_ICON = 0x00000002;
    private const uint NIF_TIP = 0x00000004;

    private const uint IMAGE_ICON = 1;
    private const uint LR_DEFAULTCOLOR = 0x00000000;
    private const int SM_CXSMICON = 49;
    private const int SM_CYSMICON = 50;
    private const nint IDI_APPLICATION = 32512;

    private const uint MF_STRING = 0x00000000;
    private const uint MF_GRAYED = 0x00000001;
    private const uint MF_CHECKED = 0x00000008;
    private const uint MF_POPUP = 0x00000010;
    private const uint MF_SEPARATOR = 0x00000800;
    private const uint MF_BYCOMMAND = 0x00000000;

    private const uint TPM_RIGHTBUTTON = 0x0002;
    private const uint TPM_NONOTIFY = 0x0080;
    private const uint TPM_RETURNCMD = 0x0100;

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

    private const uint CMD_LANG_AUTO = 2100;
    private const uint CMD_LANG_ZH = 2101;
    private const uint CMD_LANG_EN = 2102;

    private const uint CMD_DUR_BASE = 3000;
    private const uint TRAY_ICON_ID = 1;

    private readonly WndProcDelegate _wndProc;
    private readonly string _windowClassName;
    private readonly ushort _windowClassAtom;
    private readonly nint _ownerHwnd;
    private readonly uint _taskbarCreatedMessage;
    private nint _hIcon;
    private bool _trayIconAdded;
    private bool _disposed;

    private bool _popupEnabled;
    private bool _ctrlCCopyEnabled;
    private bool _ctrlCOverrideSelection;
    private bool _compactIconMode;
    private CopyFeedbackAnimationMode _copyFeedbackAnimation;
    private AppLanguageMode _languageMode;
    private int _displayDurationSeconds;
    private bool _autoStartEnabled;

    public event Action<bool>? PopupEnabledChanged;
    public event Action<bool>? CtrlCCopyEnabledChanged;
    public event Action<bool>? CtrlCOverrideSelectionChanged;
    public event Action<bool>? CompactIconModeChanged;
    public event Action<CopyFeedbackAnimationMode>? CopyFeedbackAnimationChanged;
    public event Action<AppLanguageMode>? LanguageModeChanged;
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
        _languageMode = initialSettings.Language;
        _displayDurationSeconds = initialSettings.DisplayDurationSeconds;
        _autoStartEnabled = actualAutoStartState;

        _taskbarCreatedMessage = RegisterWindowMessageW("TaskbarCreated");
        _wndProc = WndProc;
        _windowClassName = $"SavePop_TrayHost_{Guid.NewGuid():N}";

        nint hInstance = GetModuleHandleW(null);
        var wc = new WNDCLASSEXW
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = hInstance,
            lpszClassName = _windowClassName
        };

        _windowClassAtom = RegisterClassExW(ref wc);
        if (_windowClassAtom != 0)
        {
            _ownerHwnd = CreateWindowExW(
                0,
                _windowClassName,
                "SavePopTrayHost",
                0,
                0, 0, 0, 0,
                0,
                0,
                hInstance,
                0);
        }

        _hIcon = LoadApplicationTrayIcon(hInstance);
        AddOrUpdateTrayIcon(add: true);
    }

    public void SyncAutoStartCheck(bool isEnabled)
    {
        _autoStartEnabled = isEnabled;
    }

    private nint WndProc(nint hwnd, uint msg, nuint wParam, nint lParam)
    {
        if (msg == WM_TRAYICON)
        {
            uint mouseMsg = (uint)((ulong)lParam & 0xFFFF);
            if (mouseMsg is WM_RBUTTONUP or WM_CONTEXTMENU)
            {
                ShowNativeContextMenu();
            }

            return 0;
        }

        if (_taskbarCreatedMessage != 0 && msg == _taskbarCreatedMessage)
        {
            AddOrUpdateTrayIcon(add: true);
            return 0;
        }

        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private void AddOrUpdateTrayIcon(bool add)
    {
        if (_ownerHwnd == 0 || _disposed)
        {
            return;
        }

        var nid = new NOTIFYICONDATAW
        {
            cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
            hWnd = _ownerHwnd,
            uID = TRAY_ICON_ID,
            uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
            uCallbackMessage = WM_TRAYICON,
            hIcon = _hIcon,
            szTip = _popupEnabled ? AppStrings.TrayTooltipActive : AppStrings.TrayTooltipPaused
        };

        if (add)
        {
            _trayIconAdded = Shell_NotifyIconW(NIM_ADD, ref nid);
        }
        else if (_trayIconAdded)
        {
            _ = Shell_NotifyIconW(NIM_MODIFY, ref nid);
        }
    }

    private static nint LoadApplicationTrayIcon(nint hInstance)
    {
        int cx = 0;
        int cy = 0;
        try
        {
            uint dpi = GetDpiForSystem();
            if (dpi > 0)
            {
                cx = GetSystemMetricsForDpi(SM_CXSMICON, dpi);
                cy = GetSystemMetricsForDpi(SM_CYSMICON, dpi);
            }
        }
        catch
        {
            // Fall back to standard GetSystemMetrics on older Windows
        }

        if (cx <= 0) cx = GetSystemMetrics(SM_CXSMICON);
        if (cy <= 0) cy = GetSystemMetrics(SM_CYSMICON);
        if (cx <= 0) cx = 16;
        if (cy <= 0) cy = 16;

        // Prefer LoadIconWithScaleDown (comctl32.dll) for exact DPI match & high-quality bicubic scaling
        try
        {
            if (LoadIconWithScaleDown(hInstance, IDI_APPLICATION, cx, cy, out nint scaledIcon) == 0 && scaledIcon != 0)
            {
                return scaledIcon;
            }
        }
        catch
        {
            // Fallback below
        }

        // C# embeds <ApplicationIcon> at resource ID 32512 (IDI_APPLICATION) inside the EXE
        nint icon = LoadImageW(hInstance, IDI_APPLICATION, IMAGE_ICON, cx, cy, LR_DEFAULTCOLOR);
        if (icon != 0)
        {
            return icon;
        }

        string? exePath = RuntimeCompat.GetCurrentProcessPath();
        if (!string.IsNullOrEmpty(exePath))
        {
            icon = ExtractIconW(hInstance, exePath!, 0);
            if (icon != 0 && icon != 1)
            {
                return icon;
            }
        }

        return LoadIconW(0, IDI_APPLICATION);
    }

    private void ShowNativeContextMenu()
    {
        if (_disposed || _ownerHwnd == 0)
        {
            return;
        }

        nint rootMenu = CreatePopupMenu();
        if (rootMenu == 0)
        {
            return;
        }

        nint animSubMenu = CreatePopupMenu();
        nint durationSubMenu = CreatePopupMenu();
        nint langSubMenu = CreatePopupMenu();

        try
        {
            // Group 1: Core behavior switches
            AppendMenuW(rootMenu, MF_STRING | (_popupEnabled ? MF_CHECKED : 0), CMD_TOGGLE_POPUP, AppStrings.MenuEnablePopup);
            AppendMenuW(rootMenu, MF_STRING | (_ctrlCCopyEnabled ? MF_CHECKED : 0), CMD_TOGGLE_CTRLC, AppStrings.MenuCtrlCCopy);

            uint overrideFlags = MF_STRING
                | (_ctrlCOverrideSelection ? MF_CHECKED : 0)
                | (_ctrlCCopyEnabled ? 0 : MF_GRAYED);
            AppendMenuW(rootMenu, overrideFlags, CMD_TOGGLE_CTRLC_OVERRIDE, AppStrings.MenuCtrlCOverride);

            AppendMenuW(rootMenu, MF_SEPARATOR, 0, null);

            // Group 2: Popup appearance & timing
            AppendMenuW(rootMenu, MF_STRING | (_compactIconMode ? MF_CHECKED : 0), CMD_TOGGLE_COMPACT, AppStrings.MenuCompactIcon);

            if (animSubMenu != 0)
            {
                AppendMenuW(animSubMenu, MF_STRING, CMD_ANIM_RINGSWEEP, AppStrings.MenuAnimRingSweep);
                AppendMenuW(animSubMenu, MF_STRING, CMD_ANIM_SCALEFADE, AppStrings.MenuAnimScaleFade);
                AppendMenuW(animSubMenu, MF_STRING, CMD_ANIM_NONE, AppStrings.MenuAnimOff);

                uint activeAnimCmd = _copyFeedbackAnimation switch
                {
                    CopyFeedbackAnimationMode.ScaleFade => CMD_ANIM_SCALEFADE,
                    CopyFeedbackAnimationMode.None => CMD_ANIM_NONE,
                    _ => CMD_ANIM_RINGSWEEP
                };
                CheckMenuRadioItem(animSubMenu, CMD_ANIM_RINGSWEEP, CMD_ANIM_NONE, activeAnimCmd, MF_BYCOMMAND);
                AppendMenuW(rootMenu, MF_POPUP, (nuint)animSubMenu, AppStrings.MenuAnimation);
            }

            if (durationSubMenu != 0)
            {
                int[] durations = AppSettings.AllowedDurationsSeconds;
                uint firstDurCmd = CMD_DUR_BASE + (uint)durations[0];
                uint lastDurCmd = CMD_DUR_BASE + (uint)durations[durations.Length - 1];
                foreach (int sec in durations)
                {
                    AppendMenuW(durationSubMenu, MF_STRING, CMD_DUR_BASE + (uint)sec, AppStrings.FormatSeconds(sec));
                }

                CheckMenuRadioItem(durationSubMenu, firstDurCmd, lastDurCmd, CMD_DUR_BASE + (uint)_displayDurationSeconds, MF_BYCOMMAND);
                AppendMenuW(rootMenu, MF_POPUP, (nuint)durationSubMenu, AppStrings.MenuDuration);
            }

            if (langSubMenu != 0)
            {
                AppendMenuW(langSubMenu, MF_STRING, CMD_LANG_AUTO, AppStrings.MenuLangAuto);
                AppendMenuW(langSubMenu, MF_STRING, CMD_LANG_ZH, AppStrings.MenuLangChinese);
                AppendMenuW(langSubMenu, MF_STRING, CMD_LANG_EN, AppStrings.MenuLangEnglish);

                uint activeLangCmd = _languageMode switch
                {
                    AppLanguageMode.Chinese => CMD_LANG_ZH,
                    AppLanguageMode.English => CMD_LANG_EN,
                    _ => CMD_LANG_AUTO
                };
                CheckMenuRadioItem(langSubMenu, CMD_LANG_AUTO, CMD_LANG_EN, activeLangCmd, MF_BYCOMMAND);
                AppendMenuW(rootMenu, MF_POPUP, (nuint)langSubMenu, AppStrings.MenuLanguage);
            }

            AppendMenuW(rootMenu, MF_SEPARATOR, 0, null);

            // Group 3: System & About
            AppendMenuW(rootMenu, MF_STRING | (_autoStartEnabled ? MF_CHECKED : 0), CMD_TOGGLE_AUTOSTART, AppStrings.MenuAutoStart);
            AppendMenuW(rootMenu, MF_STRING, CMD_ABOUT, AppStrings.MenuAbout);

            AppendMenuW(rootMenu, MF_SEPARATOR, 0, null);

            // Group 4: Exit
            AppendMenuW(rootMenu, MF_STRING, CMD_EXIT, AppStrings.MenuExit);

            SetForegroundWindow(_ownerHwnd);
            GetCursorPos(out POINT pt);
            uint cmd = TrackPopupMenuEx(
                rootMenu,
                TPM_RETURNCMD | TPM_RIGHTBUTTON | TPM_NONOTIFY,
                pt.X,
                pt.Y,
                _ownerHwnd,
                0);

            PostMessageW(_ownerHwnd, WM_NULL, 0, 0);

            if (cmd != 0)
            {
                HandleMenuCommand(cmd);
            }
        }
        finally
        {
            DestroyMenu(rootMenu);
        }
    }

    private void HandleMenuCommand(uint cmd)
    {
        switch (cmd)
        {
            case CMD_TOGGLE_POPUP:
                _popupEnabled = !_popupEnabled;
                AddOrUpdateTrayIcon(add: false);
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

            case CMD_LANG_AUTO:
                _languageMode = AppLanguageMode.Auto;
                LanguageModeChanged?.Invoke(_languageMode);
                AddOrUpdateTrayIcon(add: false);
                break;

            case CMD_LANG_ZH:
                _languageMode = AppLanguageMode.Chinese;
                LanguageModeChanged?.Invoke(_languageMode);
                AddOrUpdateTrayIcon(add: false);
                break;

            case CMD_LANG_EN:
                _languageMode = AppLanguageMode.English;
                LanguageModeChanged?.Invoke(_languageMode);
                AddOrUpdateTrayIcon(add: false);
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

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_trayIconAdded && _ownerHwnd != 0)
        {
            var nid = new NOTIFYICONDATAW
            {
                cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
                hWnd = _ownerHwnd,
                uID = TRAY_ICON_ID
            };
            _ = Shell_NotifyIconW(NIM_DELETE, ref nid);
            _trayIconAdded = false;
        }

        if (_hIcon != 0)
        {
            _ = DestroyIcon(_hIcon);
            _hIcon = 0;
        }

        if (_ownerHwnd != 0)
        {
            _ = DestroyWindow(_ownerHwnd);
        }

        if (_windowClassAtom != 0)
        {
            _ = UnregisterClassW(_windowClassName, GetModuleHandleW(null));
        }
    }

    private delegate nint WndProcDelegate(nint hwnd, uint msg, nuint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEXW
    {
        public uint cbSize;
        public uint style;
        public nint lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public nint hInstance;
        public nint hIcon;
        public nint hCursor;
        public nint hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public nint hIconSm;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATAW
    {
        public uint cbSize;
        public nint hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public nint hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public uint uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public nint hBalloonIcon;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandleW(string? lpModuleName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClassExW(ref WNDCLASSEXW lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool UnregisterClassW(string lpClassName, nint hInstance);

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

    [DllImport("user32.dll")]
    private static extern nint DefWindowProcW(nint hWnd, uint msg, nuint wParam, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessageW(string lpString);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int nIndex, uint dpi);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern int LoadIconWithScaleDown(nint hinst, nint pszName, int cx, int cy, out nint phico);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint LoadImageW(nint hInst, nint name, uint type, int cx, int cy, uint fuLoad);

    [DllImport("user32.dll")]
    private static extern nint LoadIconW(nint hInstance, nint lpIconName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(nint hIcon);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern nint ExtractIconW(nint hInst, string lpszExeFileName, uint nIconIndex);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIconW(uint dwMessage, ref NOTIFYICONDATAW lpData);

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

    [DllImport("uxtheme.dll", EntryPoint = "#135")]
    private static extern int SetPreferredAppMode(int preferredAppMode);

    [DllImport("uxtheme.dll", EntryPoint = "#136")]
    private static extern void FlushMenuThemes();
}
