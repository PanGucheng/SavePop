using System.Runtime.InteropServices;
using System.Windows;
using SavePop.Adapters.Input;
using SavePop.Adapters.Office;
using SavePop.App.Tray;
using SavePop.App.UI;
using SavePop.Core.Interfaces;
using SavePop.Core.Localization;
using SavePop.Core.Models;
using SavePop.Core.Services;

namespace SavePop.App;

public partial class App : System.Windows.Application
{
    static App()
    {
        AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges", false);
    }

    private SingleInstanceGuard? _singleInstance;
    private SettingsStore? _settingsStore;
    private RegistryAutoStartManager? _autoStartManager;
    private AppSettings _settings = new();

    private OfficeDocumentQueryService? _queryService;
    private Win32FileClipboardService? _clipboardService;
    private Win32InputAndWindowMonitor? _inputMonitor;
    private SaveMonitorCoordinator? _coordinator;
    private CopyPopupWindow? _popupWindow;
    private AboutWindow? _aboutWindow;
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
        AppStrings.ApplyLanguage(_settings.Language);

        bool actualAutoStart = _autoStartManager.IsEnabled();

        IDocumentAdapter[] adapters =
        [
            new WordDocumentAdapter(),
            new ExcelDocumentAdapter(),
            new PowerPointDocumentAdapter(),
            new WpsUnifiedDocumentAdapter(),
            new EdgePdfDocumentAdapter()
        ];

        _queryService = new OfficeDocumentQueryService(adapters);
        _clipboardService = new Win32FileClipboardService();
        _coordinator = new SaveMonitorCoordinator(_queryService, _clipboardService)
        {
            IsEnabled = _settings.PopupEnabled,
            CtrlCCopyEnabled = _settings.CtrlCCopyEnabled,
            CtrlCOverrideSelection = _settings.CtrlCOverrideSelection
        };

        // Pre-warm popup window handle so the very first Ctrl+S has zero WPF/D3D cold-start lag;
        // TrimWorkingSet below still reclaims startup pages back down to ~10 MB while idle.
        _ = new System.Windows.Interop.WindowInteropHelper(EnsurePopupWindow()).EnsureHandle();

        _coordinator.PopupReady += OnCoordinatorPopupReady;
        _coordinator.PopupDismissRequested += OnCoordinatorPopupDismissRequested;
        _coordinator.QuickCopyRequested += OnCoordinatorQuickCopyRequested;

        _inputMonitor = new Win32InputAndWindowMonitor();
        _inputMonitor.SaveShortcutPressed += hwnd => _coordinator?.OnSaveShortcutPressed(hwnd);
        _inputMonitor.CopyShortcutPressed += () => _coordinator?.OnCopyShortcutPressed();
        _inputMonitor.EscapePressed += () => _coordinator?.OnEscapePressed();
        _inputMonitor.TypingActivityDetected += () => _coordinator?.OnTypingActivityDetected();
        _inputMonitor.MouseButtonPressed += OnGlobalMouseButtonPressed;
        _inputMonitor.ForegroundWindowChanged += hwnd => _coordinator?.OnForegroundWindowChanged(hwnd);
        _inputMonitor.WindowClosedOrMinimized += hwnd => _coordinator?.OnWindowClosedOrMinimized(hwnd);
        _inputMonitor.Start();

        _trayController = new TrayIconController(_settings, actualAutoStart);
        _trayController.PopupEnabledChanged += OnPopupEnabledChanged;
        _trayController.CtrlCCopyEnabledChanged += OnCtrlCCopyEnabledChanged;
        _trayController.CtrlCOverrideSelectionChanged += OnCtrlCOverrideSelectionChanged;
        _trayController.CompactIconModeChanged += OnCompactIconModeChanged;
        _trayController.CopyFeedbackAnimationChanged += OnCopyFeedbackAnimationChanged;
        _trayController.LanguageModeChanged += OnLanguageModeChanged;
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
            _popupWindow.SetCompactIconMode(_settings.CompactIconMode);
            _popupWindow.SetCopyFeedbackAnimation(_settings.CopyFeedbackAnimation);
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
            _popupWindow?.FadeOutAndHide();
        });
    }

    private void OnCoordinatorQuickCopyRequested(PopupTarget target)
    {
        Dispatcher.BeginInvoke(async () =>
        {
            if (_popupWindow is not null && _popupWindow.IsInReadyState)
            {
                await _popupWindow.TriggerQuickCopyAsync(target);
            }
        });
    }

    private void OnGlobalMouseButtonPressed(int screenX, int screenY)
    {
        if (_coordinator?.CurrentPopupTarget is null)
        {
            return;
        }

        Dispatcher.BeginInvoke(() =>
        {
            if (_popupWindow is not null && _popupWindow.IsVisible &&
                !_popupWindow.IsScreenPointInsideCard(screenX, screenY))
            {
                _coordinator?.OnOutsideClickDetected();
            }
        });
    }

    private async Task OnPopupCopyRequestedAsync(PopupTarget target, bool viaCtrlCShortcut)
    {
        if (_coordinator is null || _popupWindow is null)
        {
            return;
        }

        ClipboardCopyResult result = await _coordinator.ExecuteCopyAsync(target, viaCtrlCShortcut);

        await Dispatcher.InvokeAsync(() =>
        {
            if (result.Status == ClipboardCopyStatus.SkippedSelection)
            {
                _popupWindow.HideImmediately();
            }
            else if (result.IsSuccess)
            {
                _popupWindow.ShowSuccessResult();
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

    private void OnCtrlCCopyEnabledChanged(bool enabled)
    {
        _settings = _settings with { CtrlCCopyEnabled = enabled };
        if (_coordinator is not null)
        {
            _coordinator.CtrlCCopyEnabled = enabled;
        }

        _settingsStore?.Save(_settings);
    }

    private void OnCtrlCOverrideSelectionChanged(bool enabled)
    {
        _settings = _settings with { CtrlCOverrideSelection = enabled };
        if (_coordinator is not null)
        {
            _coordinator.CtrlCOverrideSelection = enabled;
        }

        _settingsStore?.Save(_settings);
    }

    private void OnCompactIconModeChanged(bool enabled)
    {
        _settings = _settings with { CompactIconMode = enabled };
        _popupWindow?.SetCompactIconMode(enabled);
        _settingsStore?.Save(_settings);
    }

    private void OnCopyFeedbackAnimationChanged(CopyFeedbackAnimationMode mode)
    {
        _settings = _settings with { CopyFeedbackAnimation = mode };
        _popupWindow?.SetCopyFeedbackAnimation(mode);
        _settingsStore?.Save(_settings);
    }

    private void OnLanguageModeChanged(AppLanguageMode mode)
    {
        _settings = _settings with { Language = mode };
        AppStrings.ApplyLanguage(mode);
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
        if (_aboutWindow is not null && _aboutWindow.IsVisible)
        {
            _aboutWindow.Activate();
            return;
        }

        _aboutWindow = new AboutWindow();
        _aboutWindow.Closed += (_, _) => _aboutWindow = null;
        _aboutWindow.Show();
        _aboutWindow.Activate();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _inputMonitor?.Dispose();
        _coordinator?.Dispose();
        _queryService?.Dispose();

        if (_aboutWindow is not null)
        {
            _aboutWindow.Close();
            _aboutWindow = null;
        }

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
