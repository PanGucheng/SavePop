using Microsoft.Win32;

namespace SavePop.App.UI;

public static class ThemeDetector
{
    private const string PersonalizeKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    public static bool IsDarkMode()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath, writable: false);
            object? value = key?.GetValue("AppsUseLightTheme");
            if (value is int intVal)
            {
                return intVal == 0;
            }
        }
        catch
        {
            // Fallback to light theme
        }

        return false;
    }
}
