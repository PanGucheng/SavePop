using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SavePop.Core.Localization;

namespace SavePop.App.UI;

public partial class AboutWindow : Window
{
    private const string AuthorGitHubUrl = "https://github.com/PanGucheng";
    private const string RepoUrl = "https://github.com/PanGucheng/SavePop";

    private bool _isDark;

    public AboutWindow()
    {
        InitializeComponent();
        ApplyLocalization();
        LoadDeveloperAvatar();
        ApplyTheme(ThemeDetector.IsDarkMode());
    }

    private void ApplyLocalization()
    {
        Title = AppStrings.AboutTitle;
        SubtitleText.Text = AppStrings.AboutSubtitle;
        DescText.Text = AppStrings.AboutDescription;
        Tag1Text.Text = AppStrings.AboutTagOffline;
        Tag2Text.Text = AppStrings.AboutTagNoKeylog;
        Tag3Text.Text = AppStrings.AboutTagVerified;
        AuthorLabel.Text = AppStrings.AboutDeveloperLabel;
        RepoLabel.Text = AppStrings.AboutRepoLabel;
        OkBtnText.Text = AppStrings.AboutOk;
    }

    private void LoadDeveloperAvatar()
    {
        try
        {
            using Stream? stream = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("SavePop.App.cider-avatar.jpg");
            if (stream is null)
            {
                AvatarEllipse.Visibility = Visibility.Collapsed;
                return;
            }

            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();

            AvatarEllipse.Fill = new ImageBrush(bitmap)
            {
                Stretch = Stretch.UniformToFill
            };
        }
        catch
        {
            AvatarEllipse.Visibility = Visibility.Collapsed;
        }
    }

    private void ApplyTheme(bool isDark)
    {
        _isDark = isDark;

        if (isDark)
        {
            CardBorder.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(40, 40, 44));
            CardBorder.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(74, 74, 82));
            CardShadow.Opacity = 0.45;

            var primary = new SolidColorBrush(System.Windows.Media.Color.FromRgb(243, 244, 246));
            var secondary = new SolidColorBrush(System.Windows.Media.Color.FromRgb(185, 193, 206));
            var muted = new SolidColorBrush(System.Windows.Media.Color.FromRgb(138, 146, 160));
            var link = new SolidColorBrush(System.Windows.Media.Color.FromRgb(147, 197, 253));

            TitleText.Foreground = primary;
            AuthorNameText.Foreground = primary;
            SubtitleText.Foreground = muted;
            DescText.Foreground = secondary;
            AuthorLabel.Foreground = muted;
            RepoLabel.Foreground = muted;
            LicenseText.Foreground = muted;
            CloseIconPath.Stroke = muted;

            VersionBadge.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(30, 58, 138));
            VersionText.Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(191, 219, 254));

            var tagBg = new SolidColorBrush(System.Windows.Media.Color.FromRgb(52, 52, 58));
            Tag1.Background = tagBg;
            Tag2.Background = tagBg;
            Tag3.Background = tagBg;
            Tag1Text.Foreground = secondary;
            Tag2Text.Foreground = secondary;
            Tag3Text.Foreground = secondary;

            InfoPanel.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(33, 33, 37));
            InfoPanel.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(62, 62, 70));
            AvatarEllipse.Stroke = new SolidColorBrush(System.Windows.Media.Color.FromRgb(82, 82, 91));

            GitHubLinkPill.Background = System.Windows.Media.Brushes.Transparent;
            RepoLinkPill.Background = System.Windows.Media.Brushes.Transparent;
            GitHubLinkText.Foreground = link;
            RepoLinkText.Foreground = link;

            OkBtn.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(37, 99, 235));
        }
        else
        {
            CardBorder.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(253, 253, 254));
            CardBorder.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(218, 222, 228));
            CardShadow.Opacity = 0.20;

            var primary = new SolidColorBrush(System.Windows.Media.Color.FromRgb(24, 24, 27));
            var secondary = new SolidColorBrush(System.Windows.Media.Color.FromRgb(71, 85, 105));
            var muted = new SolidColorBrush(System.Windows.Media.Color.FromRgb(113, 124, 140));
            var link = new SolidColorBrush(System.Windows.Media.Color.FromRgb(37, 99, 235));

            TitleText.Foreground = primary;
            AuthorNameText.Foreground = primary;
            SubtitleText.Foreground = muted;
            DescText.Foreground = secondary;
            AuthorLabel.Foreground = muted;
            RepoLabel.Foreground = muted;
            LicenseText.Foreground = muted;
            CloseIconPath.Stroke = muted;

            VersionBadge.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(219, 234, 254));
            VersionText.Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(29, 78, 216));

            var tagBg = new SolidColorBrush(System.Windows.Media.Color.FromRgb(241, 245, 249));
            Tag1.Background = tagBg;
            Tag2.Background = tagBg;
            Tag3.Background = tagBg;
            Tag1Text.Foreground = secondary;
            Tag2Text.Foreground = secondary;
            Tag3Text.Foreground = secondary;

            InfoPanel.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(248, 250, 252));
            InfoPanel.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(226, 232, 240));
            AvatarEllipse.Stroke = new SolidColorBrush(System.Windows.Media.Color.FromRgb(203, 213, 225));

            GitHubLinkPill.Background = System.Windows.Media.Brushes.Transparent;
            RepoLinkPill.Background = System.Windows.Media.Brushes.Transparent;
            GitHubLinkText.Foreground = link;
            RepoLinkText.Foreground = link;

            OkBtn.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(37, 99, 235));
        }
    }

    private void InteractiveControl_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Stop bubbling to CardBorder so DragMove() does not swallow MouseLeftButtonUp
        e.Handled = true;
    }

    private void CardBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!e.Handled && e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key is Key.Escape or Key.Enter)
        {
            Close();
        }
    }

    private void CloseIconBtn_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        CloseIconBtn.Background = new SolidColorBrush(_isDark
            ? System.Windows.Media.Color.FromRgb(58, 58, 66)
            : System.Windows.Media.Color.FromRgb(236, 240, 244));
    }

    private void CloseIconBtn_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        CloseIconBtn.Background = System.Windows.Media.Brushes.Transparent;
    }

    private void CloseIconBtn_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        Close();
    }

    private void LinkPill_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (sender is Border border)
        {
            border.Background = new SolidColorBrush(_isDark
                ? System.Windows.Media.Color.FromRgb(50, 58, 74)
                : System.Windows.Media.Color.FromRgb(226, 238, 254));
        }
    }

    private void LinkPill_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (sender is Border border)
        {
            border.Background = System.Windows.Media.Brushes.Transparent;
        }
    }

    private void GitHubLink_Click(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        OpenUrl(AuthorGitHubUrl);
    }

    private void RepoLink_Click(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        OpenUrl(RepoUrl);
    }

    private void OkBtn_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        OkBtn.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(29, 78, 216));
    }

    private void OkBtn_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        OkBtn.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(37, 99, 235));
    }

    private void OkBtn_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        Close();
    }

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url)
            {
                UseShellExecute = true
            });
        }
        catch
        {
            // Ignore browser launch errors
        }
    }
}
