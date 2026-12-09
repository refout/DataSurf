using System.Text.Json;
using DataSurf.Core.Settings;

namespace DataSurf.Core.Tests;

/// <summary>IDE 缩放百分比：默认值、持久化往返、非法值夹档与恢复默认。</summary>
public sealed class UiSettingsZoomTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "datasurf-zoom-" + Guid.NewGuid().ToString("N"));

    public UiSettingsZoomTests()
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
    public void ZoomPercentDefaultsRoundTripsClampsAndResetsToDefault()
    {
        var fresh = UiSettings.Load(FilePath);
        Assert.Equal(100, fresh.ZoomPercent);

        fresh.ZoomPercent = 125;
        fresh.Save();
        Assert.Equal(125, UiSettings.Load(FilePath).ZoomPercent);

        fresh.ZoomPercent = 150;
        fresh.Save();
        Assert.Equal(150, UiSettings.Load(FilePath).ZoomPercent);

        File.WriteAllText(FilePath, JsonSerializer.Serialize(new { zoomPercent = 260 }));
        Assert.Equal(200, UiSettings.Load(FilePath).ZoomPercent);

        File.WriteAllText(FilePath, JsonSerializer.Serialize(new { zoomPercent = 40 }));
        Assert.Equal(100, UiSettings.Load(FilePath).ZoomPercent);

        Assert.Equal(100, new UiSettings(string.Empty).ZoomPercent);
    }
}
