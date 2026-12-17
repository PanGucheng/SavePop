using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SavePop.Core.Services;

namespace SavePop.App.UI;

public partial class CopyPopupWindow : Window
{
    private const double CardWidthDip = 112.0;
    private const double CardHeightDip = 38.0;
    private const double ShadowMarginDip = 10.0;
    private const double CursorOffsetDip = 16.0;

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WM_MOUSEACTIVATE = 0x0021;
    private const int MA_NOACTIVATE = 3;

    private static readonly nint HWND_TOPMOST = new(-1);
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const int SW_SHOWNOACTIVATE = 4;

    private readonly DispatcherTimer _autoHideTimer;
    private DateTimeOffset _timerStartedAt;
    private TimeSpan _remainingDuration = TimeSpan.FromSeconds(3);
    private TimeSpan _configuredDuration = TimeSpan.FromSeconds(3);

    private PopupTarget? _currentTarget;
    private bool _isHovered;
    private bool _isPressed;
    private bool _isInResultState;
    private bool _isBusyCopying;
    private bool _isDarkTheme;
    private bool _isHiding;

    public CopyPopupWindow()
    {
        InitializeComponent();

        _autoHideTimer = new DispatcherTimer();
        _autoHideTimer.Tick += AutoHideTimer_Tick;

        ApplyTheme(ThemeDetector.IsDarkMode());
    }

    public event Func<PopupTarget, Task>? CopyRequested;
    public event Action? PopupHidden;

    public void SetDisplayDurationSeconds(int seconds)
    {
        _configuredDuration = TimeSpan.FromSeconds(Math.Clamp(seconds, 1, 30));
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        nint hwnd = new WindowInteropHelper(this).Handle;
        int exStyle = GetWindowLongW(hwnd, GWL_EXSTYLE);
        exStyle |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
        _ = SetWindowLongW(hwnd, GWL_EXSTYLE, exStyle);

        HwndSource? source = HwndSource.FromHwnd(hwnd);
        source?.AddHook(WndProc);
    }

    private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == WM_MOUSEACTIVATE)
        {
            handled = true;
            return new nint(MA_NOACTIVATE);
        }

        return 0;
    }

    public void ShowForTarget(PopupTarget target)
    {
        _currentTarget = target;
        _isInResultState = false;
        _isBusyCopying = false;
        _isPressed = false;
        _isHiding = false;

        ApplyTheme(ThemeDetector.IsDarkMode());
        SetVisualReadyState();

        // Cancel any running fade-out animation
        BeginAnimation(OpacityProperty, null);

        PopupPhysicalPlacement placement = PopupPositioner.ComputePlacementNearCursor(
            CardWidthDip,
            CardHeightDip,
            ShadowMarginDip,
            CursorOffsetDip);

        // Ensure Win32 handle exists without activating the window
        var helper = new WindowInteropHelper(this);
        nint hwnd = helper.EnsureHandle();

        if (!IsVisible)
        {
            Opacity = 0;
            ShowWindow(hwnd, SW_SHOWNOACTIVATE);
            Visibility = Visibility.Visible;
        }

        SetWindowPos(
            hwnd,
            HWND_TOPMOST,
            placement.WindowLeftPx,
            placement.WindowTopPx,
            0,
            0,
            SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);

        // Subtle fade-in
        var fadeIn = new DoubleAnimation(Opacity, 1.0, TimeSpan.FromMilliseconds(120))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        BeginAnimation(OpacityProperty, fadeIn);

        StartAutoHideCountdown(_configuredDuration);
    }

    public void ShowSuccessResult(string text = "已复制")
    {
        _isInResultState = true;
        _isBusyCopying = false;
        _isHiding = false;

        CopyIconCanvas.Visibility = Visibility.Collapsed;
        ErrorIconCanvas.Visibility = Visibility.Collapsed;
        CheckIconCanvas.Visibility = Visibility.Visible;
        LabelText.Text = text;
        CardBorder.Cursor = System.Windows.Input.Cursors.Arrow;

        System.Windows.Media.Color green = _isDarkTheme
            ? System.Windows.Media.Color.FromRgb(74, 222, 128)
            : System.Windows.Media.Color.FromRgb(22, 163, 74);

        CheckIconPath.Stroke = new SolidColorBrush(green);
        LabelText.Foreground = new SolidColorBrush(green);

        UpdateCardSurface(isHover: false);
        StartAutoHideCountdown(TimeSpan.FromMilliseconds(800), ignoreHover: true);
    }

    public void ShowFailureResult(string text)
    {
        _isInResultState = true;
        _isBusyCopying = false;
        _isHiding = false;

        CopyIconCanvas.Visibility = Visibility.Collapsed;
        CheckIconCanvas.Visibility = Visibility.Collapsed;
        ErrorIconCanvas.Visibility = Visibility.Visible;
        LabelText.Text = string.IsNullOrWhiteSpace(text) ? "无法复制" : text;
        CardBorder.Cursor = System.Windows.Input.Cursors.Arrow;

        System.Windows.Media.Color errColor = _isDarkTheme
            ? System.Windows.Media.Color.FromRgb(248, 113, 113)
            : System.Windows.Media.Color.FromRgb(220, 38, 38);

        ErrorIconPath.Stroke = new SolidColorBrush(errColor);
        LabelText.Foreground = new SolidColorBrush(errColor);

        UpdateCardSurface(isHover: false);
        StartAutoHideCountdown(TimeSpan.FromMilliseconds(1500), ignoreHover: true);
    }

    public void HideImmediately()
    {
        _autoHideTimer.Stop();
        _isHiding = false;
        _isHovered = false;
        _isPressed = false;
        _isBusyCopying = false;
        _currentTarget = null;

        BeginAnimation(OpacityProperty, null);
        if (IsVisible)
        {
            Hide();
            PopupHidden?.Invoke();
        }
    }

    private void FadeOutAndHide()
    {
        if (!IsVisible || _isHiding)
        {
            return;
        }

        _isHiding = true;
        _autoHideTimer.Stop();

        var fadeOut = new DoubleAnimation(Opacity, 0.0, TimeSpan.FromMilliseconds(150))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
        };
        fadeOut.Completed += (_, _) =>
        {
            if (_isHiding)
            {
                HideImmediately();
            }
        };
        BeginAnimation(OpacityProperty, fadeOut);
    }

    private void SetVisualReadyState()
    {
        CopyIconCanvas.Visibility = Visibility.Visible;
        CheckIconCanvas.Visibility = Visibility.Collapsed;
        ErrorIconCanvas.Visibility = Visibility.Collapsed;
        LabelText.Text = "复制文件";
        CardBorder.Cursor = System.Windows.Input.Cursors.Hand;

        System.Windows.Media.Color fg = _isDarkTheme
            ? System.Windows.Media.Color.FromRgb(243, 244, 246)
            : System.Windows.Media.Color.FromRgb(24, 24, 27);

        System.Windows.Media.Color iconColor = _isDarkTheme
            ? System.Windows.Media.Color.FromRgb(147, 197, 253)
            : System.Windows.Media.Color.FromRgb(37, 99, 235);

        LabelText.Foreground = new SolidColorBrush(fg);
        CopyIconPath.Stroke = new SolidColorBrush(iconColor);
        UpdateCardSurface(_isHovered);
    }

    private void ApplyTheme(bool isDark)
    {
        _isDarkTheme = isDark;
        CardShadow.Opacity = isDark ? 0.42 : 0.18;
        UpdateCardSurface(_isHovered);
    }

    private void UpdateCardSurface(bool isHover)
    {
        System.Windows.Media.Color bg;
        System.Windows.Media.Color border;

        if (_isDarkTheme)
        {
            bg = isHover && !_isInResultState
                ? System.Windows.Media.Color.FromRgb(56, 56, 62)
                : System.Windows.Media.Color.FromRgb(40, 40, 44);
            border = System.Windows.Media.Color.FromRgb(74, 74, 82);
        }
        else
        {
            bg = isHover && !_isInResultState
                ? System.Windows.Media.Color.FromRgb(241, 245, 249)
                : System.Windows.Media.Color.FromRgb(253, 253, 254);
            border = System.Windows.Media.Color.FromRgb(218, 222, 228);
        }

        CardBorder.Background = new SolidColorBrush(bg);
        CardBorder.BorderBrush = new SolidColorBrush(border);
    }

    private void StartAutoHideCountdown(TimeSpan duration, bool ignoreHover = false)
    {
        _autoHideTimer.Stop();
        _remainingDuration = duration;
        _timerStartedAt = DateTimeOffset.UtcNow;

        if (_isHovered && !ignoreHover)
        {
            return;
        }

        _autoHideTimer.Interval = duration;
        _autoHideTimer.Start();
    }

    private void AutoHideTimer_Tick(object? sender, EventArgs e)
    {
        _autoHideTimer.Stop();
        FadeOutAndHide();
    }

    private void CardBorder_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _isHovered = true;
        UpdateCardSurface(isHover: true);

        if (!_isInResultState && _autoHideTimer.IsEnabled)
        {
            TimeSpan elapsed = DateTimeOffset.UtcNow - _timerStartedAt;
            TimeSpan remaining = _remainingDuration - elapsed;
            _remainingDuration = remaining > TimeSpan.FromMilliseconds(400)
                ? remaining
                : TimeSpan.FromMilliseconds(400);
            _autoHideTimer.Stop();
        }
    }

    private void CardBorder_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _isHovered = false;
        _isPressed = false;
        UpdateCardSurface(isHover: false);

        if (!_isInResultState && !_isBusyCopying && !_isHiding && IsVisible)
        {
            _timerStartedAt = DateTimeOffset.UtcNow;
            _autoHideTimer.Interval = _remainingDuration;
            _autoHideTimer.Start();
        }
    }

    private void CardBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_isInResultState || _isBusyCopying)
        {
            return;
        }

        _isPressed = true;
        e.Handled = true;
    }

    private async void CardBorder_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isPressed || _isInResultState || _isBusyCopying || _currentTarget is null)
        {
            return;
        }

        _isPressed = false;
        _isBusyCopying = true;
        _autoHideTimer.Stop();
        e.Handled = true;

        PopupTarget target = _currentTarget;
        if (CopyRequested is not null)
        {
            await CopyRequested.Invoke(target);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLongW(nint hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLongW(nint hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint hWnd, int nCmdShow);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(
        nint hWnd,
        nint hWndInsertAfter,
        int X,
        int Y,
        int cx,
        int cy,
        uint uFlags);
}
