using System.Runtime.InteropServices;
using System.Windows;
using SavePop.Adapters.Input;
using SavePop.Adapters.Office;
using SavePop.App.Tray;
using SavePop.App.UI;
using SavePop.Core.Interfaces;
using SavePop.Core.Models;
using SavePop.Core.Services;

namespace SavePop.App;

public partial class App : System.Windows.Application
{
    private SingleInstanceGuard? _singleInstance;
    private SettingsStore? _settingsStore;
    private RegistryAutoStartManager? _autoStartManager;
    private AppSettings _settings = new();

    private OfficeDocumentQueryService? _queryService;
    private Win32FileClipboardService? _clipboardService;
    private Win32InputAndWindowMonitor? _inputMonitor;
    private SaveMonitorCoordinator? _coordinator;
    private CopyPopupWindow? _popupWindow;
    private TrayIconController? _trayController;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new SingleInstanceGuard();
        if (!_singleInstance.TryAcquire())
        {
            _singleInstance.Dispose();
            _singleInstance = null;
            Shutdown(0);
            return;
        }

        _settingsStore = new SettingsStore();
        _autoStartManager = new RegistryAutoStartManager();
        _settings = _settingsStore.Load();

        bool actualAutoStart = _autoStartManager.IsEnabled();

        IDocumentAdapter[] adapters =
        [
            new WordDocumentAdapter(),
            new ExcelDocumentAdapter(),
            new PowerPointDocumentAdapter(),
            new WpsUnifiedDocumentAdapter()
        ];

        _queryService = new OfficeDocumentQueryService(adapters);
        _clipboardService = new Win32FileClipboardService();
        _coordinator = new SaveMonitorCoordinator(_queryService, _clipboardService)
        {
            IsEnabled = _settings.PopupEnabled
        };

        _coordinator.PopupReady += OnCoordinatorPopupReady;
        _coordinator.PopupDismissRequested += OnCoordinatorPopupDismissRequested;

        _inputMonitor = new Win32InputAndWindowMonitor();
        _inputMonitor.SaveShortcutPressed += hwnd => _coordinator?.OnSaveShortcutPressed(hwnd);
        _inputMonitor.EscapePressed += () => _coordinator?.OnEscapePressed();
        _inputMonitor.TypingActivityDetected += () => _coordinator?.OnTypingActivityDetected();
        _inputMonitor.ForegroundWindowChanged += hwnd => _coordinator?.OnForegroundWindowChanged(hwnd);
        _inputMonitor.WindowClosedOrMinimized += hwnd => _coordinator?.OnWindowClosedOrMinimized(hwnd);
        _inputMonitor.Start();

        _trayController = new TrayIconController(_settings, actualAutoStart);
        _trayController.PopupEnabledChanged += OnPopupEnabledChanged;
        _trayController.DisplayDurationChanged += OnDisplayDurationChanged;
        _trayController.AutoStartChanged += OnAutoStartChanged;
        _trayController.AboutRequested += OnAboutRequested;
        _trayController.ExitRequested += () => Shutdown(0);

        // Trim one-time startup decompression/init pages from the working set once idle
        _ = Task.Run(async () =>
        {
            await Task.Delay(1200);
            TrimWorkingSet();
        });
    }

    private CopyPopupWindow EnsurePopupWindow()
    {
        if (_popupWindow is null)
        {
            _popupWindow = new CopyPopupWindow();
            _popupWindow.SetDisplayDurationSeconds(_settings.DisplayDurationSeconds);
            _popupWindow.CopyRequested += OnPopupCopyRequestedAsync;
            _popupWindow.PopupHidden += () => _coordinator?.NotifyPopupHidden();
        }

        return _popupWindow;
    }

    private void OnCoordinatorPopupReady(PopupTarget target)
    {
        Dispatcher.BeginInvoke(() =>
        {
            EnsurePopupWindow().ShowForTarget(target);
        });
    }

    private void OnCoordinatorPopupDismissRequested(PopupDismissReason reason)
    {
        Dispatcher.BeginInvoke(() =>
        {
            _popupWindow?.HideImmediately();
        });
    }

    private async Task OnPopupCopyRequestedAsync(PopupTarget target)
    {
        if (_coordinator is null || _popupWindow is null)
        {
            return;
        }

        ClipboardCopyResult result = await _coordinator.ExecuteCopyAsync(target);

        await Dispatcher.InvokeAsync(() =>
        {
            if (result.IsSuccess)
            {
                _popupWindow.ShowSuccessResult("已复制");
            }
            else
            {
                _popupWindow.ShowFailureResult(result.Message);
            }
        });
    }

    private void OnPopupEnabledChanged(bool enabled)
    {
        _settings = _settings with { PopupEnabled = enabled };
        if (_coordinator is not null)
        {
            _coordinator.IsEnabled = enabled;
        }

        _settingsStore?.Save(_settings);
    }

    private void OnDisplayDurationChanged(int seconds)
    {
        _settings = _settings with { DisplayDurationSeconds = seconds };
        _popupWindow?.SetDisplayDurationSeconds(seconds);
        _settingsStore?.Save(_settings);
    }

    private void OnAutoStartChanged(bool enabled)
    {
        if (_autoStartManager is null)
        {
            return;
        }

        bool ok = _autoStartManager.SetEnabled(enabled);
        bool actual = _autoStartManager.IsEnabled();
        _trayController?.SyncAutoStartCheck(actual);

        if (ok)
        {
            _settings = _settings with { AutoStart = actual };
            _settingsStore?.Save(_settings);
        }
    }

    private void OnAboutRequested()
    {
        System.Windows.MessageBox.Show(
            "SavePop v1.1\n\n" +
            "在 Word / Excel / PowerPoint / WPS（文字、表格、演示）中按 Ctrl+S 确认保存后，点击鼠标旁「复制文件」即可直接粘贴文件。\n\n" +
            "• 完全离线，不联网、不记录按键、不修改办公软件设置\n" +
            "• 复制效果与资源管理器一致，不移动或删除原文件",
            "关于 SavePop",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _inputMonitor?.Dispose();
        _coordinator?.Dispose();
        _queryService?.Dispose();

        if (_popupWindow is not null)
        {
            _popupWindow.HideImmediately();
            _popupWindow.Close();
            _popupWindow = null;
        }

        _trayController?.Dispose();
        _singleInstance?.Dispose();

        base.OnExit(e);
    }

    private static void TrimWorkingSet()
    {
        try
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, blocking: false);
            _ = SetProcessWorkingSetSize(GetCurrentProcess(), -1, -1);
        }
        catch
        {
            // Ignore best-effort trim
        }
    }

    [DllImport("kernel32.dll")]
    private static extern nint GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessWorkingSetSize(nint hProcess, nint dwMinimumWorkingSetSize, nint dwMaximumWorkingSetSize);
}
