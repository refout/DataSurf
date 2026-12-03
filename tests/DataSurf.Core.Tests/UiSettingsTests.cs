using DataSurf.Core.Settings;
using Xunit;

namespace DataSurf.Core.Tests;

public sealed class UiSettingsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ds-ui-" + Guid.NewGuid().ToString("N")[..8]);

    [Fact]
    public void ThemeModeAndRowLimitRoundTrip()
    {
        Directory.CreateDirectory(_folder);
        var path = Path.Combine(_folder, "ui.json");
        var settings = UiSettings.Load(path);
        settings.ThemeMode = "system";
        settings.DefaultRowLimit = 1000;
        settings.Save();

        var reloaded = UiSettings.Load(path);
        Assert.Equal("system", reloaded.ThemeMode);
        Assert.Equal(1000, reloaded.DefaultRowLimit);
    }

    [Fact]
    public void OldDarkThemeFlagFoldsIntoMode()
    {
        Directory.CreateDirectory(_folder);
        var path = Path.Combine(_folder, "ui.json");
        File.WriteAllText(path, "{\"darkTheme\":false}");
        var settings = UiSettings.Load(path);
        Assert.Equal("light", settings.ThemeMode);
        Assert.False(settings.DarkTheme);
    }

    [Fact]
    public void BrokenFileFallsBackToDefaults()
    {
        Directory.CreateDirectory(_folder);
        var path = Path.Combine(_folder, "ui.json");
        File.WriteAllText(path, "{not json");
        var settings = UiSettings.Load(path);
        Assert.Equal("dark", settings.ThemeMode);
        Assert.Equal(500, settings.DefaultRowLimit);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }
}
