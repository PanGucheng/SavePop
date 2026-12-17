using System.Runtime.InteropServices;
using SavePop.Adapters.Native;
using SavePop.Core.Interfaces;

namespace SavePop.Adapters.Input;

/// <summary>
/// Listens for Ctrl+S via Windows Raw Input (non-intercepting, never logs keystrokes)
/// and tracks foreground / window close / minimize changes via SetWinEventHook on a
/// lightweight message-only thread with 0% idle CPU.
/// </summary>
public sealed class Win32InputAndWindowMonitor : IInputAndWindowMonitor
{
    private const int WM_INPUT = 0x00FF;
    private const int WM_QUIT = 0x0012;
    private const int WM_DESTROY = 0x0002;
    private const nint HWND_MESSAGE = -3;

    private const ushort HID_USAGE_PAGE_GENERIC = 0x01;
    private const ushort HID_USAGE_GENERIC_MOUSE = 0x02;
    private const ushort HID_USAGE_GENERIC_KEYBOARD = 0x06;
    private const uint RIDEV_INPUTSINK = 0x00000100;
    private const uint RIDEV_REMOVE = 0x00000001;
    private const uint RID_INPUT = 0x10000003;
    private const uint RIM_TYPEMOUSE = 0;
    private const uint RIM_TYPEKEYBOARD = 1;
    private const ushort RI_KEY_BREAK = 0x0001;
    private const ushort RI_MOUSE_LEFT_BUTTON_DOWN = 0x0001;
    private const ushort RI_MOUSE_RIGHT_BUTTON_DOWN = 0x0004;
    private const ushort RI_MOUSE_MIDDLE_BUTTON_DOWN = 0x0010;
    private const ushort RI_MOUSE_ANY_BUTTON_DOWN =
        RI_MOUSE_LEFT_BUTTON_DOWN | RI_MOUSE_RIGHT_BUTTON_DOWN | RI_MOUSE_MIDDLE_BUTTON_DOWN;

    private const ushort VK_C = 0x43;
    private const ushort VK_S = 0x53;
    private const ushort VK_ESCAPE = 0x1B;
    private const int VK_SHIFT = 0x10;
    private const int VK_CONTROL = 0x11;
    private const int VK_MENU = 0x12;
    private const int VK_LWIN = 0x5B;
    private const int VK_RWIN = 0x5C;
    private const ushort VK_LSHIFT = 0xA0;
    private const ushort VK_RSHIFT = 0xA1;
    private const ushort VK_LCONTROL = 0xA2;
    private const ushort VK_RCONTROL = 0xA3;
    private const ushort VK_LMENU = 0xA4;
    private const ushort VK_RMENU = 0xA5;

    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    private const uint EVENT_SYSTEM_MINIMIZESTART = 0x0016;
    private const uint EVENT_OBJECT_DESTROY = 0x8001;
    private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    private const uint WINEVENT_SKIPOWNPROCESS = 0x0002;
    private const int OBJID_WINDOW = 0;

    private readonly ManualResetEventSlim _started = new(false);
    private Thread? _thread;
    private uint _threadId;
    private nint _messageHwnd;
    private nint _foregroundHook;
    private nint _minimizeHook;
    private nint _destroyHook;
    private WndProcDelegate? _wndProcDelegate;
    private WinEventDelegate? _winEventDelegate;
    private ushort _classAtom;
    private string? _className;
    private bool _sKeyDown;
    private bool _cKeyDown;
    private volatile bool _startedFlag;
    private volatile bool _disposed;

    public event Action<nint>? SaveShortcutPressed;
    public event Action? CopyShortcutPressed;
    public event Action? EscapePressed;
    public event Action? TypingActivityDetected;
    public event Action<int, int>? MouseButtonPressed;
    public event Action<nint>? ForegroundWindowChanged;
    public event Action<nint>? WindowClosedOrMinimized;

    public void Start()
    {
        if (_disposed || _startedFlag)
        {
            return;
        }

        _startedFlag = true;
        _thread = new Thread(MessageLoop)
        {
            IsBackground = true,
            Name = "SavePop.InputWindowMonitor"
        };
        _thread.Start();
        _started.Wait(TimeSpan.FromSeconds(3));
    }

    private void MessageLoop()
    {
        _threadId = GetCurrentThreadId();
        _wndProcDelegate = WndProc;
        _winEventDelegate = OnWinEvent;

        _className = $"SavePop_MsgWnd_{Guid.NewGuid():N}";
        var wc = new WNDCLASSEXW
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProcDelegate),
            hInstance = GetModuleHandleW(null),
            lpszClassName = _className
        };

        _classAtom = RegisterClassExW(ref wc);
        if (_classAtom != 0)
        {
            _messageHwnd = CreateWindowExW(
                0,
                _className,
                "SavePopInputSink",
                0,
                0, 0, 0, 0,
                HWND_MESSAGE,
                0,
                wc.hInstance,
                0);
        }

        if (_messageHwnd != 0)
        {
            RegisterKeyboardRawInput(_messageHwnd);
        }

        _foregroundHook = SetWinEventHook(
            EVENT_SYSTEM_FOREGROUND,
            EVENT_SYSTEM_FOREGROUND,
            0,
            _winEventDelegate,
            0,
            0,
            WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);

        _minimizeHook = SetWinEventHook(
            EVENT_SYSTEM_MINIMIZESTART,
            EVENT_SYSTEM_MINIMIZESTART,
            0,
            _winEventDelegate,
            0,
            0,
            WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);

        _destroyHook = SetWinEventHook(
            EVENT_OBJECT_DESTROY,
            EVENT_OBJECT_DESTROY,
            0,
            _winEventDelegate,
            0,
            0,
            WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);

        _started.Set();

        while (GetMessageW(out MSG msg, 0, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessageW(ref msg);
        }

        CleanupOnThread();
    }

    private void CleanupOnThread()
    {
        if (_foregroundHook != 0)
        {
            UnhookWinEvent(_foregroundHook);
            _foregroundHook = 0;
        }

        if (_minimizeHook != 0)
        {
            UnhookWinEvent(_minimizeHook);
            _minimizeHook = 0;
        }

        if (_destroyHook != 0)
        {
            UnhookWinEvent(_destroyHook);
            _destroyHook = 0;
        }

        if (_messageHwnd != 0)
        {
            UnregisterKeyboardRawInput();
            DestroyWindow(_messageHwnd);
            _messageHwnd = 0;
        }

        if (_classAtom != 0 && _className is not null)
        {
            UnregisterClassW(_className, GetModuleHandleW(null));
            _classAtom = 0;
        }
    }

    private nint WndProc(nint hwnd, uint msg, nuint wParam, nint lParam)
    {
        if (msg == WM_INPUT)
        {
            ProcessRawInput(lParam);
            return 0;
        }

        if (msg == WM_DESTROY)
        {
            PostQuitMessage(0);
            return 0;
        }

        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private unsafe void ProcessRawInput(nint hRawInput)
    {
        uint size = 0;
        uint headerSize = (uint)sizeof(RAWINPUTHEADER);
        if (GetRawInputData(hRawInput, RID_INPUT, 0, ref size, headerSize) != 0 || size == 0 || size > 512)
        {
            return;
        }

        byte* buffer = stackalloc byte[(int)size];
        if (GetRawInputData(hRawInput, RID_INPUT, (nint)buffer, ref size, headerSize) != size)
        {
            return;
        }

        RAWINPUTHEADER* header = (RAWINPUTHEADER*)buffer;
        if (header->dwType == RIM_TYPEMOUSE)
        {
            RAWMOUSE* mouse = (RAWMOUSE*)(buffer + headerSize);
            if ((mouse->usButtonFlags & RI_MOUSE_ANY_BUTTON_DOWN) != 0 && GetCursorPos(out POINT pt))
            {
                MouseButtonPressed?.Invoke(pt.X, pt.Y);
            }

            return;
        }

        if (header->dwType != RIM_TYPEKEYBOARD)
        {
            return;
        }

        RAWKEYBOARD* kb = (RAWKEYBOARD*)(buffer + headerSize);
        ushort vkey = kb->VKey;
        bool isKeyUp = (kb->Flags & RI_KEY_BREAK) != 0;

        if (vkey == VK_S)
        {
            if (isKeyUp)
            {
                _sKeyDown = false;
                return;
            }

            bool wasDown = _sKeyDown;
            _sKeyDown = true;

            if (IsPlainCtrlPressed())
            {
                // Ignore key auto-repeat while Ctrl+S is held down continuously
                if (!wasDown)
                {
                    nint fg = Win32WindowHelper.GetForegroundWindowHandle();
                    nint root = fg == 0 ? 0 : Win32WindowHelper.GetRootWindow(fg);
                    if (root != 0)
                    {
                        SaveShortcutPressed?.Invoke(root);
                    }
                }

                return;
            }
        }

        if (vkey == VK_C)
        {
            if (isKeyUp)
            {
                _cKeyDown = false;
                return;
            }

            bool wasDown = _cKeyDown;
            _cKeyDown = true;

            if (IsPlainCtrlPressed())
            {
                if (!wasDown)
                {
                    CopyShortcutPressed?.Invoke();
                }

                return;
            }
        }

        if (isKeyUp)
        {
            return;
        }

        if (vkey == VK_ESCAPE)
        {
            EscapePressed?.Invoke();
            return;
        }

        if (!IsModifierKey(vkey))
        {
            TypingActivityDetected?.Invoke();
        }
    }

    private void OnWinEvent(
        nint hWinEventHook,
        uint eventType,
        nint hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        if (hwnd == 0)
        {
            return;
        }

        if (eventType == EVENT_SYSTEM_FOREGROUND)
        {
            nint root = Win32WindowHelper.GetRootWindow(hwnd);
            ForegroundWindowChanged?.Invoke(root);
        }
        else if (eventType == EVENT_SYSTEM_MINIMIZESTART)
        {
            nint root = Win32WindowHelper.GetRootWindow(hwnd);
            WindowClosedOrMinimized?.Invoke(root);
        }
        else if (eventType == EVENT_OBJECT_DESTROY && idObject == OBJID_WINDOW && idChild == 0)
        {
            WindowClosedOrMinimized?.Invoke(hwnd);
        }
    }

    private static bool IsPlainCtrlPressed()
    {
        bool ctrl = (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0;
        if (!ctrl)
        {
            return false;
        }

        bool alt = (GetAsyncKeyState(VK_MENU) & 0x8000) != 0;
        bool shift = (GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0;
        bool lwin = (GetAsyncKeyState(VK_LWIN) & 0x8000) != 0;
        bool rwin = (GetAsyncKeyState(VK_RWIN) & 0x8000) != 0;

        return !alt && !shift && !lwin && !rwin;
    }

    private static bool IsModifierKey(ushort vkey)
    {
        return vkey is VK_SHIFT or VK_CONTROL or VK_MENU or VK_LWIN or VK_RWIN
            or VK_LSHIFT or VK_RSHIFT or VK_LCONTROL or VK_RCONTROL or VK_LMENU or VK_RMENU;
    }

    private static void RegisterKeyboardRawInput(nint targetHwnd)
    {
        RAWINPUTDEVICE[] devices =
        [
            new RAWINPUTDEVICE
            {
                usUsagePage = HID_USAGE_PAGE_GENERIC,
                usUsage = HID_USAGE_GENERIC_KEYBOARD,
                dwFlags = RIDEV_INPUTSINK,
                hwndTarget = targetHwnd
            },
            new RAWINPUTDEVICE
            {
                usUsagePage = HID_USAGE_PAGE_GENERIC,
                usUsage = HID_USAGE_GENERIC_MOUSE,
                dwFlags = RIDEV_INPUTSINK,
                hwndTarget = targetHwnd
            }
        ];

        _ = RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
    }

    private static void UnregisterKeyboardRawInput()
    {
        RAWINPUTDEVICE[] devices =
        [
            new RAWINPUTDEVICE
            {
                usUsagePage = HID_USAGE_PAGE_GENERIC,
                usUsage = HID_USAGE_GENERIC_KEYBOARD,
                dwFlags = RIDEV_REMOVE,
                hwndTarget = 0
            },
            new RAWINPUTDEVICE
            {
                usUsagePage = HID_USAGE_PAGE_GENERIC,
                usUsage = HID_USAGE_GENERIC_MOUSE,
                dwFlags = RIDEV_REMOVE,
                hwndTarget = 0
            }
        ];

        _ = RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_threadId != 0)
        {
            PostThreadMessageW(_threadId, WM_QUIT, 0, 0);
        }

        if (_thread is not null && Thread.CurrentThread != _thread && _thread.IsAlive)
        {
            _thread.Join(TimeSpan.FromSeconds(2));
        }

        _started.Dispose();
    }

    private delegate nint WndProcDelegate(nint hwnd, uint msg, nuint wParam, nint lParam);

    private delegate void WinEventDelegate(
        nint hWinEventHook,
        uint eventType,
        nint hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime);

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

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public nint hwnd;
        public uint message;
        public nuint wParam;
        public nint lParam;
        public uint time;
        public int ptX;
        public int ptY;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTDEVICE
    {
        public ushort usUsagePage;
        public ushort usUsage;
        public uint dwFlags;
        public nint hwndTarget;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTHEADER
    {
        public uint dwType;
        public uint dwSize;
        public nint hDevice;
        public nuint wParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct RAWMOUSE
    {
        [FieldOffset(0)] public ushort usFlags;
        [FieldOffset(4)] public uint ulButtons;
        [FieldOffset(4)] public ushort usButtonFlags;
        [FieldOffset(6)] public ushort usButtonData;
        [FieldOffset(8)] public uint ulRawButtons;
        [FieldOffset(12)] public int lLastX;
        [FieldOffset(16)] public int lLastY;
        [FieldOffset(20)] public uint ulExtraInformation;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWKEYBOARD
    {
        public ushort MakeCode;
        public ushort Flags;
        public ushort Reserved;
        public ushort VKey;
        public uint Message;
        public uint ExtraInformation;
    }

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandleW(string? lpModuleName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClassExW(ref WNDCLASSEXW lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool UnregisterClassW(string lpClassName, nint hInstance);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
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

    [DllImport("user32.dll")]
    private static extern int GetMessageW(out MSG lpMsg, nint hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern nint DispatchMessageW(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern void PostQuitMessage(int nExitCode);

    [DllImport("user32.dll")]
    private static extern bool PostThreadMessageW(uint idThread, uint msg, nuint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] pRawInputDevices, uint uiNumDevices, uint cbSize);

    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(nint hRawInput, uint uiCommand, nint pData, ref uint pcbSize, uint cbSizeHeader);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern nint SetWinEventHook(
        uint eventMin,
        uint eventMax,
        nint hmodWinEventProc,
        WinEventDelegate lpfnWinEventProc,
        uint idProcess,
        uint idThread,
        uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(nint hWinEventHook);
}
