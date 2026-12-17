using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace SavePop.Adapters.Native;

public static class Win32WindowHelper
{
    public const uint OBJID_NATIVEOM = 0xFFFFFFF0;
    public static readonly Guid IID_IDispatch = new("00020400-0000-0000-C000-000000000046");

    private const uint GW_OWNER = 4;
    private const uint GA_ROOT = 2;
    private const uint GA_ROOTOWNER = 3;

    private static readonly HashSet<string> OfficeDocumentTopClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "OpusApp",
        "XLMAIN",
        "PPTFrameClass",
        "PP12FrameClass",
        "PP11FrameClass",
        "PP10FrameClass",
        "Prometheus"
    };

    private static readonly string[] KnownDialogClassPrefixes =
    [
        "#32770",
        "NUIDialog",
        "bosa_sdm_",
        "MsoSplash",
        "NetUIHWND",
        "Net UI Tool Window"
    ];

    public static nint GetForegroundWindowHandle() => GetForegroundWindow();

    public static bool IsWindowAlive(nint hwnd) => hwnd != 0 && IsWindow(hwnd);

    public static bool IsWindowVisibleHandle(nint hwnd) => hwnd != 0 && IsWindowVisible(hwnd);

    public static nint GetRootWindow(nint hwnd) => hwnd == 0 ? 0 : GetAncestor(hwnd, GA_ROOT);

    public static string GetWindowClassName(nint hwnd)
    {
        if (hwnd == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder(256);
        int len = GetClassNameW(hwnd, sb, sb.Capacity);
        return len > 0 ? sb.ToString(0, len) : string.Empty;
    }

    public static uint GetWindowProcessId(nint hwnd)
    {
        if (hwnd == 0)
        {
            return 0;
        }

        _ = GetWindowThreadProcessId(hwnd, out uint pid);
        return pid;
    }

    private static readonly ConcurrentDictionary<uint, string> ProcessNameCache = new();

    public static string GetWindowProcessName(nint hwnd)
    {
        uint pid = GetWindowProcessId(hwnd);
        if (pid == 0)
        {
            return string.Empty;
        }

        if (ProcessNameCache.TryGetValue(pid, out string? cached))
        {
            return cached;
        }

        try
        {
            using Process proc = Process.GetProcessById((int)pid);
            string name = proc.ProcessName;
            if (ProcessNameCache.Count > 128)
            {
                ProcessNameCache.Clear();
            }

            ProcessNameCache[pid] = name;
            return name;
        }
        catch
        {
            return string.Empty;
        }
    }

    public static bool IsWpsProcess(nint hwnd)
    {
        string name = GetWindowProcessName(hwnd);
        return name.Equals("wps", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("et", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("wpp", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("wpsoffice", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Determines whether candidateHwnd is an owned dialog (e.g., Save As / Print / Alert dialog)
    /// belonging to the tracked Office top-level window rather than another document or app.
    /// </summary>
    public static bool IsOwnedDialogOrRelatedWindow(nint candidateHwnd, nint trackedTopLevelHwnd)
    {
        if (candidateHwnd == 0 || trackedTopLevelHwnd == 0)
        {
            return false;
        }

        nint candidateRoot = GetRootWindow(candidateHwnd);
        if (candidateRoot == trackedTopLevelHwnd)
        {
            return true;
        }

        string candidateClass = GetWindowClassName(candidateRoot);
        if (OfficeDocumentTopClasses.Contains(candidateClass))
        {
            // Switched to a DIFFERENT Office document window
            return false;
        }

        // Walk owner chain to see if trackedTopLevelHwnd owns this dialog
        nint current = candidateRoot;
        for (int depth = 0; depth < 8 && current != 0; depth++)
        {
            nint owner = GetWindow(current, GW_OWNER);
            if (owner == trackedTopLevelHwnd)
            {
                return true;
            }

            current = owner;
        }

        nint rootOwner = GetAncestor(candidateRoot, GA_ROOTOWNER);
        if (rootOwner == trackedTopLevelHwnd)
        {
            return true;
        }

        // Fallback: same process AND recognized Office/Windows modal dialog class
        uint trackedPid = GetWindowProcessId(trackedTopLevelHwnd);
        uint candidatePid = GetWindowProcessId(candidateRoot);
        if (trackedPid != 0 && trackedPid == candidatePid)
        {
            foreach (string prefix in KnownDialogClassPrefixes)
            {
                if (candidateClass.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static List<nint> FindChildWindowsByClass(nint parentHwnd, string targetClassName)
    {
        var visibleMatches = new List<nint>();
        var hiddenMatches = new List<nint>();

        if (parentHwnd == 0 || !IsWindow(parentHwnd))
        {
            return visibleMatches;
        }

        EnumChildWindows(parentHwnd, (childHwnd, _) =>
        {
            string cls = GetWindowClassName(childHwnd);
            if (string.Equals(cls, targetClassName, StringComparison.OrdinalIgnoreCase))
            {
                if (IsWindowVisible(childHwnd))
                {
                    visibleMatches.Add(childHwnd);
                }
                else
                {
                    hiddenMatches.Add(childHwnd);
                }
            }

            return true;
        }, 0);

        visibleMatches.AddRange(hiddenMatches);
        return visibleMatches;
    }

    public static List<(nint Hwnd, string ClassName)> FindChildWindowsByClasses(
        nint parentHwnd,
        IReadOnlySet<string> targetClassNames)
    {
        var visibleMatches = new List<(nint, string)>();
        var hiddenMatches = new List<(nint, string)>();

        if (parentHwnd == 0 || !IsWindow(parentHwnd))
        {
            return visibleMatches;
        }

        EnumChildWindows(parentHwnd, (childHwnd, _) =>
        {
            string cls = GetWindowClassName(childHwnd);
            if (targetClassNames.Contains(cls))
            {
                if (IsWindowVisible(childHwnd))
                {
                    visibleMatches.Add((childHwnd, cls));
                }
                else
                {
                    hiddenMatches.Add((childHwnd, cls));
                }
            }

            return true;
        }, 0);

        visibleMatches.AddRange(hiddenMatches);
        return visibleMatches;
    }

    public static bool TryGetNativeObjectModel(nint childHwnd, out object? comObject, out int hr)
    {
        comObject = null;
        Guid iid = IID_IDispatch;
        hr = AccessibleObjectFromWindow(childHwnd, OBJID_NATIVEOM, ref iid, out object? ppv);
        if (hr == 0 && ppv is not null)
        {
            comObject = ppv;
            return true;
        }

        return false;
    }

    private delegate bool EnumWindowsProc(nint hwnd, nint lParam);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool IsWindow(nint hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint hWnd);

    [DllImport("user32.dll")]
    private static extern nint GetAncestor(nint hwnd, uint gaFlags);

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint hWnd, uint uCmd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassNameW(nint hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(nint hWndParent, EnumWindowsProc lpEnumFunc, nint lParam);

    [DllImport("oleacc.dll")]
    private static extern int AccessibleObjectFromWindow(
        nint hwnd,
        uint dwId,
        ref Guid riid,
        [MarshalAs(UnmanagedType.IDispatch)] out object? ppvObject);
}
