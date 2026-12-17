using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SavePop.Core.Compat;
using SavePop.Core.Localization;

namespace SavePop.Core.Services;

public enum CopyFeedbackAnimationMode
{
    None = 0,
    ScaleFade = 2,
    RingSweep = 4
}

public sealed record AppSettings
{
    public static readonly int[] AllowedDurationsSeconds = [2, 3, 5, 10];

    public bool PopupEnabled { get; init; } = true;
    public bool CtrlCCopyEnabled { get; init; } = true;
    public bool CtrlCOverrideSelection { get; init; } = true;
    public bool CompactIconMode { get; init; } = false;
    public CopyFeedbackAnimationMode CopyFeedbackAnimation { get; init; } = CopyFeedbackAnimationMode.RingSweep;
    public AppLanguageMode Language { get; init; } = AppLanguageMode.Auto;
    public int DisplayDurationSeconds { get; init; } = 3;
    public bool AutoStart { get; init; } = false;

    public AppSettings Sanitize()
    {
        int duration = AllowedDurationsSeconds.Contains(DisplayDurationSeconds)
            ? DisplayDurationSeconds
            : 3;

        CopyFeedbackAnimationMode anim = Enum.IsDefined(typeof(CopyFeedbackAnimationMode), CopyFeedbackAnimation)
            ? CopyFeedbackAnimation
            : CopyFeedbackAnimationMode.RingSweep;

        AppLanguageMode lang = Enum.IsDefined(typeof(AppLanguageMode), Language)
            ? Language
            : AppLanguageMode.Auto;

        return this with
        {
            DisplayDurationSeconds = duration,
            CopyFeedbackAnimation = anim,
            Language = lang
        };
    }
}

public sealed class SettingsStore
{
    public string SettingsFilePath { get; }

    public SettingsStore(string? customSettingsFilePath = null)
    {
        if (customSettingsFilePath is not null && !string.IsNullOrWhiteSpace(customSettingsFilePath))
        {
            SettingsFilePath = customSettingsFilePath;
        }
        else
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            SettingsFilePath = Path.Combine(localAppData, "SavePop", "settings.json");
        }
    }

    /// <summary>
    /// Loads persisted settings if the file exists. Never creates the file or directory on first run.
    /// </summary>
    public AppSettings Load()
    {
        if (!File.Exists(SettingsFilePath))
        {
            return new AppSettings();
        }

        try
        {
            string json = File.ReadAllText(SettingsFilePath, Encoding.UTF8);
            var defaults = new AppSettings();

            var parsed = new AppSettings
            {
                PopupEnabled = ReadBool(json, "popupEnabled", defaults.PopupEnabled),
                CtrlCCopyEnabled = ReadBool(json, "ctrlCCopyEnabled", defaults.CtrlCCopyEnabled),
                CtrlCOverrideSelection = ReadBool(json, "ctrlCOverrideSelection", defaults.CtrlCOverrideSelection),
                CompactIconMode = ReadBool(json, "compactIconMode", defaults.CompactIconMode),
                CopyFeedbackAnimation = (CopyFeedbackAnimationMode)ReadInt(json, "copyFeedbackAnimation", (int)defaults.CopyFeedbackAnimation),
                Language = (AppLanguageMode)ReadInt(json, "language", (int)defaults.Language),
                DisplayDurationSeconds = ReadInt(json, "displayDurationSeconds", defaults.DisplayDurationSeconds),
                AutoStart = ReadBool(json, "autoStart", defaults.AutoStart)
            };

            return parsed.Sanitize();
        }
        catch
        {
            return new AppSettings();
        }
    }

    /// <summary>
    /// Persists settings only when explicitly modified by the user.
    /// </summary>
    public void Save(AppSettings settings)
    {
        AppSettings s = settings.Sanitize();
        string? dir = Path.GetDirectoryName(SettingsFilePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine($"  \"popupEnabled\": {(s.PopupEnabled ? "true" : "false")},");
        sb.AppendLine($"  \"ctrlCCopyEnabled\": {(s.CtrlCCopyEnabled ? "true" : "false")},");
        sb.AppendLine($"  \"ctrlCOverrideSelection\": {(s.CtrlCOverrideSelection ? "true" : "false")},");
        sb.AppendLine($"  \"compactIconMode\": {(s.CompactIconMode ? "true" : "false")},");
        sb.AppendLine($"  \"copyFeedbackAnimation\": {(int)s.CopyFeedbackAnimation},");
        sb.AppendLine($"  \"language\": {(int)s.Language},");
        sb.AppendLine($"  \"displayDurationSeconds\": {s.DisplayDurationSeconds},");
        sb.AppendLine($"  \"autoStart\": {(s.AutoStart ? "true" : "false")}");
        sb.AppendLine("}");

        string tempPath = SettingsFilePath + ".tmp";
        File.WriteAllText(tempPath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        RuntimeCompat.MoveFileOverwrite(tempPath, SettingsFilePath);
    }

    private static bool ReadBool(string json, string key, bool fallback)
    {
        Match m = Regex.Match(json, $"\"{Regex.Escape(key)}\"\\s*:\\s*(true|false)", RegexOptions.IgnoreCase);
        if (m.Success)
        {
            return string.Equals(m.Groups[1].Value, "true", StringComparison.OrdinalIgnoreCase);
        }

        return fallback;
    }

    private static int ReadInt(string json, string key, int fallback)
    {
        Match m = Regex.Match(json, $"\"{Regex.Escape(key)}\"\\s*:\\s*(-?\\d+)", RegexOptions.IgnoreCase);
        if (m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int val))
        {
            return val;
        }

        return fallback;
    }
}
