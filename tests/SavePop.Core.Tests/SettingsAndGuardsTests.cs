using SavePop.Core.Localization;
using SavePop.Core.Services;

namespace SavePop.Core.Tests;

public class SettingsAndGuardsTests
{
    [Fact]
    public void SettingsStore_LoadWithoutFile_ReturnsDefaultsAndDoesNotCreateFile()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"SavePop_Settings_{Guid.NewGuid():N}");
        string filePath = Path.Combine(tempDir, "settings.json");

        try
        {
            var store = new SettingsStore(filePath);
            AppSettings loaded = store.Load();

            Assert.True(loaded.PopupEnabled);
            Assert.True(loaded.CtrlCCopyEnabled);
            Assert.True(loaded.CtrlCOverrideSelection);
            Assert.False(loaded.CompactIconMode);
            Assert.Equal(CopyFeedbackAnimationMode.RingSweep, loaded.CopyFeedbackAnimation);
            Assert.Equal(AppLanguageMode.Auto, loaded.Language);
            Assert.Equal(3, loaded.DisplayDurationSeconds);
            Assert.False(loaded.AutoStart);
            Assert.False(File.Exists(filePath));
            Assert.False(Directory.Exists(tempDir));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
            }
        }
    }

    [Fact]
    public void SettingsStore_SaveAndLoad_RoundTripsAndSanitizesInvalidDuration()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"SavePop_Settings_{Guid.NewGuid():N}");
        string filePath = Path.Combine(tempDir, "settings.json");

        try
        {
            var store = new SettingsStore(filePath);
            store.Save(new AppSettings
            {
                PopupEnabled = false,
                CtrlCCopyEnabled = false,
                CtrlCOverrideSelection = false,
                CompactIconMode = true,
                CopyFeedbackAnimation = CopyFeedbackAnimationMode.ScaleFade,
                Language = AppLanguageMode.English,
                DisplayDurationSeconds = 5,
                AutoStart = true
            });

            Assert.True(File.Exists(filePath));
            AppSettings loaded = store.Load();
            Assert.False(loaded.PopupEnabled);
            Assert.False(loaded.CtrlCCopyEnabled);
            Assert.False(loaded.CtrlCOverrideSelection);
            Assert.True(loaded.CompactIconMode);
            Assert.Equal(CopyFeedbackAnimationMode.ScaleFade, loaded.CopyFeedbackAnimation);
            Assert.Equal(AppLanguageMode.English, loaded.Language);
            Assert.Equal(5, loaded.DisplayDurationSeconds);
            Assert.True(loaded.AutoStart);

            // Invalid duration falls back to 3s
            store.Save(new AppSettings { DisplayDurationSeconds = 99 });
            Assert.Equal(3, store.Load().DisplayDurationSeconds);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
            }
        }
    }

    [Fact]
    public void SingleInstanceGuard_BlocksSecondInstanceAndReleasesOnDispose()
    {
        string mutexName = $@"Local\SavePop_TestMutex_{Guid.NewGuid():N}";

        using var first = new SingleInstanceGuard(mutexName);
        Assert.True(first.TryAcquire());

        using (var second = new SingleInstanceGuard(mutexName))
        {
            Assert.False(second.TryAcquire());
        }

        first.Dispose();

        using var third = new SingleInstanceGuard(mutexName);
        Assert.True(third.TryAcquire());
    }
}
