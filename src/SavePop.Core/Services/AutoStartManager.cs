using Microsoft.Win32;
using SavePop.Core.Compat;

namespace SavePop.Core.Services;

public interface IAutoStartManager
{
    bool IsEnabled();
    bool SetEnabled(bool enabled, string? executablePath = null);
}

public sealed class RegistryAutoStartManager : IAutoStartManager
{
    private const string RunSubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private readonly string _valueName;

    public RegistryAutoStartManager(string valueName = "SavePop")
    {
        _valueName = valueName;
    }

    public bool IsEnabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunSubKeyPath, writable: false);
            object? value = key?.GetValue(_valueName);
            return value is string s && !string.IsNullOrWhiteSpace(s);
        }
        catch
        {
            return false;
        }
    }

    public bool SetEnabled(bool enabled, string? executablePath = null)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.CreateSubKey(RunSubKeyPath, writable: true);
            if (key is null)
            {
                return false;
            }

            if (enabled)
            {
                string? exe = string.IsNullOrWhiteSpace(executablePath)
                    ? RuntimeCompat.GetCurrentProcessPath()
                    : executablePath;

                if (string.IsNullOrWhiteSpace(exe))
                {
                    return false;
                }

                key.SetValue(_valueName, $"\"{exe}\"", RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue(_valueName, throwOnMissingValue: false);
            }

            return true;
        }
        catch
        {
            return false;
        }
    }
}
