using System.Text.Json;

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
    public int DisplayDurationSeconds { get; init; } = 3;
    public bool AutoStart { get; init; } = false;

    public AppSettings Sanitize()
    {
        int duration = AllowedDurationsSeconds.Contains(DisplayDurationSeconds)
            ? DisplayDurationSeconds
            : 3;

        CopyFeedbackAnimationMode anim = Enum.IsDefined(CopyFeedbackAnimation)
            ? CopyFeedbackAnimation
            : CopyFeedbackAnimationMode.RingSweep;

        return this with
        {
            DisplayDurationSeconds = duration,
            CopyFeedbackAnimation = anim
        };
    }
}

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public string SettingsFilePath { get; }

    public SettingsStore(string? customSettingsFilePath = null)
    {
        if (!string.IsNullOrWhiteSpace(customSettingsFilePath))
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
            string json = File.ReadAllText(SettingsFilePath);
            AppSettings? parsed = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            return (parsed ?? new AppSettings()).Sanitize();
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
        AppSettings sanitized = settings.Sanitize();
        string? dir = Path.GetDirectoryName(SettingsFilePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string json = JsonSerializer.Serialize(sanitized, JsonOptions);
        string tempPath = SettingsFilePath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, SettingsFilePath, overwrite: true);
    }
}
