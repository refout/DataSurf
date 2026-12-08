using System.Text.Json;
using DataSurf.Core.Settings;

namespace DataSurf.Core.Tests;

/// <summary>D23 分页偏好：位置与每页行数落盘往返，非法值回落默认，读不到不抛。</summary>
public sealed class UiSettingsPagingTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "datasurf-paging-settings-" + Guid.NewGuid().ToString("N"));

    public UiSettingsPagingTests()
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
    public void PagingPositionAndPageSizeRoundTripThroughFile()
    {
        var settings = UiSettings.Load(FilePath);
        settings.PagingControlPosition = "editorToolbar";
        settings.DefaultPageSize = 250;
        settings.Save();

        var loaded = UiSettings.Load(FilePath);

        Assert.Equal("editorToolbar", loaded.PagingControlPosition);
        Assert.Equal(250, loaded.DefaultPageSize);
    }

    [Fact]
    public void MissingFieldsFallBackToDefaults()
    {
        var loaded = UiSettings.Load(FilePath);

        Assert.Equal("gridRight", loaded.PagingControlPosition);
        Assert.Equal(500, loaded.DefaultPageSize);
    }

    [Fact]
    public void InvalidPositionNormalizesToDefault()
    {
        File.WriteAllText(FilePath, JsonSerializer.Serialize(new { pagingControlPosition = "nowhere" }));

        var loaded = UiSettings.Load(FilePath);

        Assert.Equal("gridRight", loaded.PagingControlPosition);
    }

    /// <summary>旧版贴底居中落点写的是 gridBottom，读回时归到右下角；显式居中走 gridCenter 保留。</summary>
    [Fact]
    public void LegacyGridBottomNormalizesToGridRightAndCenterSurvives()
    {
        File.WriteAllText(FilePath, JsonSerializer.Serialize(new { pagingControlPosition = "gridBottom" }));
        Assert.Equal("gridRight", UiSettings.Load(FilePath).PagingControlPosition);

        File.WriteAllText(FilePath, JsonSerializer.Serialize(new { pagingControlPosition = "gridCenter" }));
        Assert.Equal("gridCenter", UiSettings.Load(FilePath).PagingControlPosition);
    }

    [Fact]
    public void NegativePageSizeFallsBackToDefault()
    {
        File.WriteAllText(FilePath, JsonSerializer.Serialize(new { defaultPageSize = -7 }));

        var loaded = UiSettings.Load(FilePath);

        Assert.Equal(500, loaded.DefaultPageSize);
    }

    [Fact]
    public void AllPageSizeZeroIsPersistedAsUnpaged()
    {
        var settings = UiSettings.Load(FilePath);
        settings.DefaultPageSize = 0;
        settings.Save();

        var loaded = UiSettings.Load(FilePath);

        Assert.Equal(0, loaded.DefaultPageSize);
    }
}
