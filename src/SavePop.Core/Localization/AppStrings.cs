using System.Globalization;
using SavePop.Core.Services;

namespace SavePop.Core.Localization;

public enum AppLanguageMode
{
    Auto = 0,
    Chinese = 1,
    English = 2
}

public static class AppStrings
{
    private static volatile bool _isEnglish = DetectSystemEnglish();

    public static bool IsEnglish => _isEnglish;

    public static void ApplyLanguage(AppLanguageMode mode)
    {
        _isEnglish = mode switch
        {
            AppLanguageMode.Chinese => false,
            AppLanguageMode.English => true,
            _ => DetectSystemEnglish()
        };
    }

    private static bool DetectSystemEnglish()
    {
        try
        {
            string name = CultureInfo.CurrentUICulture.Name;
            return !name.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    // Popup
    public static string CopyFile => _isEnglish ? "Copy File" : "复制文件";
    public static string Copied => _isEnglish ? "Copied" : "已复制";
    public static string CannotCopy => _isEnglish ? "Copy failed" : "无法复制";

    // Clipboard / verification messages
    public static string MsgInvalidPath => _isEnglish ? "Invalid path" : "文件路径无效";
    public static string MsgFileMissing => _isEnglish ? "File missing" : "文件已丢失";
    public static string MsgFileUnreadable => _isEnglish ? "File unreadable" : "文件不可读";
    public static string MsgClipboardBusy => _isEnglish ? "Clipboard busy" : "剪贴板忙，请重试";
    public static string MsgClipboardError => _isEnglish ? "Clipboard error" : "剪贴板写入失败";
    public static string MsgServiceStopped => _isEnglish ? "Service stopped" : "服务已停止";
    public static string MsgStateStale => _isEnglish ? "Request expired" : "文档状态已失效";
    public static string MsgWindowClosed => _isEnglish ? "Window closed" : "原窗口已关闭";
    public static string MsgCancelled => _isEnglish ? "Cancelled" : "操作已取消";
    public static string MsgDocUnverified => _isEnglish ? "Cannot verify doc" : "无法确认文档状态";
    public static string MsgDocSwitched => _isEnglish ? "Document switched" : "文档已切换";
    public static string MsgDocUnsaved => _isEnglish ? "Unsaved changes" : "文档尚未保存";

    // Tray menu & tooltips
    public static string TrayTooltipActive => _isEnglish
        ? "SavePop - Quick copy after Ctrl+S"
        : "SavePop - 保存后快速复制文件";

    public static string TrayTooltipPaused => _isEnglish
        ? "SavePop (Paused)"
        : "SavePop（已暂停）";

    public static string MenuEnablePopup => _isEnglish ? "Enable Save Popup" : "启用保存弹窗";
    public static string MenuCtrlCCopy => _isEnglish ? "Press Ctrl+C to Copy File" : "弹窗时 Ctrl+C 复制";
    public static string MenuCtrlCOverride => _isEnglish ? "Override Ctrl+C Even with Selection" : "有选区时 Ctrl+C 也复制文件";
    public static string MenuCompactIcon => _isEnglish ? "Compact Icon Mode" : "小图标模式";
    public static string MenuAnimation => _isEnglish ? "Copy Animation" : "复制反馈动画";
    public static string MenuAnimRingSweep => _isEnglish ? "Ring & Check" : "轻环绘勾";
    public static string MenuAnimScaleFade => _isEnglish ? "Gentle Fade" : "轻盈浮现";
    public static string MenuAnimOff => _isEnglish ? "Off" : "关闭";
    public static string MenuDuration => _isEnglish ? "Display Duration" : "显示时长";
    public static string FormatSeconds(int sec) => _isEnglish ? $"{sec} sec" : $"{sec} 秒";
    public static string MenuLanguage => _isEnglish ? "Language" : "语言 / Language";
    public static string MenuLangAuto => _isEnglish ? "System Default" : "跟随系统";
    public static string MenuLangChinese => "简体中文";
    public static string MenuLangEnglish => "English";
    public static string MenuAutoStart => _isEnglish ? "Launch at Startup" : "开机自动启动";
    public static string MenuAbout => _isEnglish ? "About SavePop" : "关于 SavePop";
    public static string MenuExit => _isEnglish ? "Exit" : "退出";

    // About window
    public static string AboutTitle => _isEnglish ? "About SavePop" : "关于 SavePop";
    public static string AboutSubtitle => _isEnglish
        ? "Save and copy the file straight to clipboard"
        : "保存即复制，一步直达剪贴板";
    public static string AboutDescription => _isEnglish
        ? "After pressing Ctrl+S in Word, Excel, PowerPoint, WPS Office, or local PDFs in Edge, press Ctrl+C or click the floating button to copy the file itself and paste it anywhere with Ctrl+V."
        : "在 Word / Excel / PowerPoint / WPS（文字、表格、演示）及 Edge 本地 PDF 中按 Ctrl+S 保存后，立刻一键或顺手 Ctrl+C 复制文件本身，直接粘贴到文件夹或聊天窗口。";
    public static string AboutTagOffline => _isEnglish ? "100% Offline" : "完全离线 · 零联网";
    public static string AboutTagNoKeylog => _isEnglish ? "No Keylogging" : "不记录按键";
    public static string AboutTagVerified => _isEnglish ? "Real Path Verified" : "真实路径二次核对";
    public static string AboutDeveloperLabel => _isEnglish ? "Developer" : "开发者";
    public static string AboutRepoLabel => _isEnglish ? "Repository" : "开源仓库";
    public static string AboutOk => _isEnglish ? "OK" : "确定";
}
