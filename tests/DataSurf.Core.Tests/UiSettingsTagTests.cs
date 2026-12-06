using DataSurf.Core.Settings;

namespace DataSurf.Core.Tests;

/// <summary>标记色与列语言标记随偏好文件落盘、重启后回读。</summary>
public class UiSettingsTagTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "datasurf-tag-settings-" + Guid.NewGuid().ToString("N"));

    public UiSettingsTagTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private string FilePath => Path.Combine(_folder, "ui.json");

    [Fact]
    public void SaveAndLoadKeepsColorAndLanguageTags()
    {
        var settings = UiSettings.Load(FilePath);
        settings.ObjectColorTags["public/demo_customer"] = "#3574F0";
        settings.ColorPropagateToSchema = true;
        settings.ColorShareAcrossConnections = true;
        settings.ColumnLanguageTags["demo_customer/email"] = "json";
        settings.Save();

        var loaded = UiSettings.Load(FilePath);

        Assert.Equal("#3574F0", loaded.ObjectColorTags["public/demo_customer"]);
        Assert.True(loaded.ColorPropagateToSchema);
        Assert.True(loaded.ColorShareAcrossConnections);
        Assert.Equal("json", loaded.ColumnLanguageTags["demo_customer/email"]);
    }

    [Fact]
    public void RemoveLanguageTagRoundTripsToEmpty()
    {
        var settings = UiSettings.Load(FilePath);
        settings.ColumnLanguageTags["demo_customer/email"] = "json";
        settings.Save();

        var loaded = UiSettings.Load(FilePath);
        loaded.ColumnLanguageTags.Remove("demo_customer/email");
        loaded.Save();

        var restored = UiSettings.Load(FilePath);
        Assert.Empty(restored.ColumnLanguageTags);
    }
}
