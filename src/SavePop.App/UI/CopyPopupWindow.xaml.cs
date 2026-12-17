using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SavePop.Core.Compat;
using SavePop.Core.Localization;
using SavePop.Core.Services;

namespace SavePop.App.UI;

public partial class CopyPopupWindow : Window
{
    private const double CardWidthDip = 112.0;
    private const double CardHeightDip = 38.0;
    private const double CompactCardSizeDip = 36.0;
    private const double ShadowMarginDip = 10.0;
    private const double CursorOffsetDip = 16.0;

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WM_MOUSEACTIVATE = 0x0021;
    private const int MA_NOACTIVATE = 3;

    private static readonly nint HWND_TOPMOST = (nint)(-1);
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
    private bool _compactIconMode;
    private CopyFeedbackAnimationMode _copyFeedbackAnimation = CopyFeedbackAnimationMode.RingSweep;

    public CopyPopupWindow()
    {
        InitializeComponent();

        _autoHideTimer = new DispatcherTimer();
        _autoHideTimer.Tick += AutoHideTimer_Tick;

        ApplyTheme(ThemeDetector.IsDarkMode());
    }

    public event Func<PopupTarget, bool, Task>? CopyRequested;
    public event Action? PopupHidden;

    public bool IsInReadyState =>
        IsVisible && !_isInResultState && !_isBusyCopying && !_isHiding && _currentTarget is not null;

    public bool IsScreenPointInsideCard(int screenX, int screenY)
    {
        if (!IsVisible || CardBorder.ActualWidth <= 0 || CardBorder.ActualHeight <= 0)
        {
            return false;
        }

        try
        {
            System.Windows.Point topLeft = CardBorder.PointToScreen(new System.Windows.Point(0, 0));
            System.Windows.Point bottomRight = CardBorder.PointToScreen(
                new System.Windows.Point(CardBorder.ActualWidth, CardBorder.ActualHeight));

            return screenX >= topLeft.X && screenX <= bottomRight.X &&
                   screenY >= topLeft.Y && screenY <= bottomRight.Y;
        }
        catch
        {
            return false;
        }
    }

    public async Task TriggerQuickCopyAsync(PopupTarget target)
    {
        if (!IsInReadyState || _currentTarget is null || _currentTarget.RequestId != target.RequestId)
        {
            return;
        }

        _isPressed = false;
        _isBusyCopying = true;
        _autoHideTimer.Stop();

        if (CopyRequested is not null)
        {
            await CopyRequested.Invoke(target, true);
        }
    }

    public void SetDisplayDurationSeconds(int seconds)
    {
        _configuredDuration = TimeSpan.FromSeconds(RuntimeCompat.Clamp(seconds, 1, 30));
    }

    public void SetCompactIconMode(bool enabled)
    {
        _compactIconMode = enabled;
        ApplyLayoutMode();
    }

    public void SetCopyFeedbackAnimation(CopyFeedbackAnimationMode mode)
    {
        _copyFeedbackAnimation = mode;
    }

    private void ApplyLayoutMode()
    {
        if (_compactIconMode)
        {
            CardBorder.MinWidth = CompactCardSizeDip;
            CardBorder.Width = CompactCardSizeDip;
            CardBorder.Height = CompactCardSizeDip;
            CardBorder.Padding = new Thickness(0);

            var noMargin = new Thickness(0);
            CopyIconCanvas.Margin = noMargin;
            CheckIconCanvas.Margin = noMargin;
            PaymentBadgeCanvas.Margin = noMargin;
            ErrorIconCanvas.Margin = noMargin;
            LabelText.Visibility = Visibility.Collapsed;
        }
        else
        {
            CardBorder.MinWidth = CardWidthDip;
            CardBorder.Width = double.NaN;
            CardBorder.Height = CardHeightDip;
            CardBorder.Padding = new Thickness(12, 0, 14, 0);

            var iconMargin = new Thickness(0, 0, 7, 0);
            CopyIconCanvas.Margin = iconMargin;
            CheckIconCanvas.Margin = iconMargin;
            PaymentBadgeCanvas.Margin = iconMargin;
            ErrorIconCanvas.Margin = iconMargin;
            LabelText.Visibility = Visibility.Visible;
        }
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
            return (nint)MA_NOACTIVATE;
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
        ApplyLayoutMode();
        SetVisualReadyState();

        // Cancel any running fade-out animation
        BeginAnimation(OpacityProperty, null);

        double cardW = _compactIconMode ? CompactCardSizeDip : CardWidthDip;
        double cardH = _compactIconMode ? CompactCardSizeDip : CardHeightDip;
        PopupPhysicalPlacement placement = PopupPositioner.ComputePlacementNearCursor(
            cardW,
            cardH,
            ShadowMarginDip,
            CursorOffsetDip);

        // Ensure Win32 handle exists without activating the window
        var helper = new WindowInteropHelper(this);
        nint hwnd = helper.EnsureHandle();

        // Instant appearance (no fade-in) for maximum responsiveness
        Opacity = 1.0;

        if (!IsVisible)
        {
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

        StartAutoHideCountdown(_configuredDuration);
    }

    public void ShowSuccessResult(string? text = null)
    {
        _isInResultState = true;
        _isBusyCopying = false;
        _isHiding = false;

        // Lock current pill width in text mode so transitioning "复制文件"/"Copy File" -> "已复制"/"Copied" never jumps horizontally
        if (!_compactIconMode && CardBorder.ActualWidth > 0)
        {
            CardBorder.Width = CardBorder.ActualWidth;
        }

        CopyIconCanvas.Visibility = Visibility.Collapsed;
        ErrorIconCanvas.Visibility = Visibility.Collapsed;

        bool useRingBadge = _copyFeedbackAnimation == CopyFeedbackAnimationMode.RingSweep;
        CheckIconCanvas.Visibility = useRingBadge ? Visibility.Collapsed : Visibility.Visible;
        PaymentBadgeCanvas.Visibility = useRingBadge ? Visibility.Visible : Visibility.Collapsed;

        LabelText.Text = string.IsNullOrWhiteSpace(text) ? AppStrings.Copied : text;
        CardBorder.Cursor = System.Windows.Input.Cursors.Arrow;

        System.Windows.Media.Color green = _isDarkTheme
            ? System.Windows.Media.Color.FromRgb(74, 222, 128)
            : System.Windows.Media.Color.FromRgb(22, 163, 74);

        CheckIconPath.Stroke = new SolidColorBrush(green);
        LabelText.Foreground = new SolidColorBrush(green);

        UpdateCardSurface(isHover: false);
        PlaySuccessFeedbackAnimation();
        StartAutoHideCountdown(TimeSpan.FromMilliseconds(useRingBadge ? 850 : 800), ignoreHover: true);
    }

    private void ResetSuccessVisualAnimations()
    {
        CheckIconCanvas.BeginAnimation(OpacityProperty, null);
        CheckIconCanvas.Opacity = 1.0;

        CheckIconScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        CheckIconScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        CheckIconScale.ScaleX = 1.0;
        CheckIconScale.ScaleY = 1.0;

        CheckIconPath.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, null);
        CheckIconPath.StrokeDashArray = null;
        CheckIconPath.StrokeDashOffset = 0;

        RingSweepPath.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, null);
        RingSweepPath.StrokeDashArray = null;
        RingSweepPath.StrokeDashOffset = 0;

        BadgeCheckPath.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, null);
        BadgeCheckPath.StrokeDashArray = null;
        BadgeCheckPath.StrokeDashOffset = 0;

        BadgeCoreScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        BadgeCoreScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        BadgeCoreScale.ScaleX = 1.0;
        BadgeCoreScale.ScaleY = 1.0;

        LabelText.BeginAnimation(OpacityProperty, null);
        LabelText.Opacity = 1.0;

        LabelTranslate.BeginAnimation(TranslateTransform.YProperty, null);
        LabelTranslate.Y = 0;
    }

    private void PlaySuccessFeedbackAnimation()
    {
        ResetSuccessVisualAnimations();

        if (_copyFeedbackAnimation == CopyFeedbackAnimationMode.None)
        {
            return;
        }

        if (_copyFeedbackAnimation == CopyFeedbackAnimationMode.RingSweep)
        {
            PlayRingSweepAnimation();
            return;
        }

        if (_copyFeedbackAnimation == CopyFeedbackAnimationMode.ScaleFade)
        {
            // Minimal Fluent-style scale-in + fade (~90ms)
            var scaleAnim = new DoubleAnimation(0.70, 1.0, TimeSpan.FromMilliseconds(90))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            CheckIconScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnim);
            CheckIconScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim);

            var fadeAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(90))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            CheckIconCanvas.BeginAnimation(OpacityProperty, fadeAnim);

            if (!_compactIconMode)
            {
                var textFade = new DoubleAnimation(0.25, 1.0, TimeSpan.FromMilliseconds(85))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                LabelText.BeginAnimation(OpacityProperty, textFade);
            }
        }
    }

    private void PlayRingSweepAnimation()
    {
        System.Windows.Media.Color trackGray = _isDarkTheme
            ? System.Windows.Media.Color.FromRgb(82, 88, 102)
            : System.Windows.Media.Color.FromRgb(218, 222, 228);

        System.Windows.Media.Color green = _isDarkTheme
            ? System.Windows.Media.Color.FromRgb(34, 197, 94)
            : System.Windows.Media.Color.FromRgb(22, 163, 74);

        RingTrackEllipse.Stroke = new SolidColorBrush(trackGray);
        RingSweepPath.Stroke = new SolidColorBrush(green);
        RingSweepPath.StrokeDashArray = new DoubleCollection { 41.0, 41.0 };
        RingSweepPath.StrokeDashOffset = 41.0;

        var ringSweep = new DoubleAnimation(41.0, 0.0, TimeSpan.FromMilliseconds(145))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
        };
        RingSweepPath.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, ringSweep);

        BadgeCheckPath.Stroke = new SolidColorBrush(green);
        BadgeCheckPath.StrokeDashArray = new DoubleCollection { 10.0, 10.0 };
        BadgeCheckPath.StrokeDashOffset = 10.0;

        var checkDraw = new DoubleAnimation(10.0, 0.0, TimeSpan.FromMilliseconds(135))
        {
            BeginTime = TimeSpan.FromMilliseconds(15),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        BadgeCheckPath.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, checkDraw);

        var subtlePop = new DoubleAnimationUsingKeyFrames();
        subtlePop.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        subtlePop.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(140))));
        subtlePop.KeyFrames.Add(new EasingDoubleKeyFrame(1.06, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(180)))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        subtlePop.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(230)))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        BadgeCoreScale.BeginAnimation(ScaleTransform.ScaleXProperty, subtlePop);
        BadgeCoreScale.BeginAnimation(ScaleTransform.ScaleYProperty, subtlePop);

        if (!_compactIconMode)
        {
            var textFade = new DoubleAnimation(0.25, 1.0, TimeSpan.FromMilliseconds(100))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            LabelText.BeginAnimation(OpacityProperty, textFade);
        }
    }

    public void ShowFailureResult(string text)
    {
        _isInResultState = true;
        _isBusyCopying = false;
        _isHiding = false;

        CopyIconCanvas.Visibility = Visibility.Collapsed;
        CheckIconCanvas.Visibility = Visibility.Collapsed;
        PaymentBadgeCanvas.Visibility = Visibility.Collapsed;
        ErrorIconCanvas.Visibility = Visibility.Visible;
        LabelText.Text = string.IsNullOrWhiteSpace(text) ? AppStrings.CannotCopy : text;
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

    public void FadeOutAndHide()
    {
        if (!IsVisible || _isHiding)
        {
            return;
        }

        _isHiding = true;
        _currentTarget = null;
        _autoHideTimer.Stop();

        var fadeOut = new DoubleAnimation(Opacity, 0.0, TimeSpan.FromMilliseconds(25))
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
        ResetSuccessVisualAnimations();
        CopyIconCanvas.Visibility = Visibility.Visible;
        CheckIconCanvas.Visibility = Visibility.Collapsed;
        PaymentBadgeCanvas.Visibility = Visibility.Collapsed;
        ErrorIconCanvas.Visibility = Visibility.Collapsed;
        LabelText.Text = AppStrings.CopyFile;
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
            await CopyRequested.Invoke(target, false);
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
