using System.Text.Json;
using DataSurf.Core.Settings;

namespace DataSurf.Core.Tests;

/// <summary>偏好文件：坏文件回退、字段往返、策略覆盖。</summary>
public sealed class UiSettingsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "datasurf-settings-" + Guid.NewGuid().ToString("N"));

    public UiSettingsTests()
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
    public void CorruptFileFallsBackToDefaultsAndFlags()
    {
        File.WriteAllText(FilePath, "{ this is not json");

        var settings = UiSettings.Load(FilePath);

        Assert.True(settings.LoadFailed);
        Assert.Equal("zh-CN", settings.Language);
        Assert.Equal(500, settings.DefaultRowLimit);
        Assert.Equal(28, settings.GridRowHeight);
        Assert.Equal("csv", settings.ExportFormat);
    }

    [Fact]
    public void SaveAndLoadKeepsRegionalGridAndExportFields()
    {
        var settings = UiSettings.Load(FilePath);
        settings.Language = "zh-CN";
        settings.TimeZone = "Asia/Tokyo";
        settings.RestoreSession = false;
        settings.Keymap = "idea";
        settings.GridRowHeight = 32;
        settings.GridFontSize = 13;
        settings.ExportFormat = "json";
        settings.ExportEncoding = "utf-8-bom";
        settings.Save();

        var loaded = UiSettings.Load(FilePath);

        Assert.False(loaded.LoadFailed);
        Assert.Equal("Asia/Tokyo", loaded.TimeZone);
        Assert.False(loaded.RestoreSession);
        Assert.Equal("idea", loaded.Keymap);
        Assert.Equal(32, loaded.GridRowHeight);
        Assert.Equal(13, loaded.GridFontSize);
        Assert.Equal("json", loaded.ExportFormat);
        Assert.Equal("utf-8-bom", loaded.ExportEncoding);
    }

    [Fact]
    public void SaveAndLoadKeepsWindowMaterialAndNormalizesInvalid()
    {
        var settings = UiSettings.Load(FilePath);
        settings.WindowMaterial = "mica";
        settings.Save();

        var loaded = UiSettings.Load(FilePath);
        Assert.Equal("mica", loaded.WindowMaterial);

        File.WriteAllText(FilePath, JsonSerializer.Serialize(new { windowMaterial = "neon" }));
        var normalized = UiSettings.Load(FilePath);
        Assert.Equal("system", normalized.WindowMaterial);
    }

    [Fact]
    public void FilterHistorySizeDefaultsToTenAndRoundTrips()
    {
        var fresh = UiSettings.Load(FilePath);
        Assert.Equal(10, fresh.FilterHistorySize);

        fresh.FilterHistorySize = 20;
        fresh.Save();

        var loaded = UiSettings.Load(FilePath);
        Assert.Equal(20, loaded.FilterHistorySize);
    }

    [Fact]
    public void FilterHistorySizeClampsOutOfRangeOnLoad()
    {
        File.WriteAllText(FilePath, JsonSerializer.Serialize(new { filterHistorySize = 500 }));
        Assert.Equal(100, UiSettings.Load(FilePath).FilterHistorySize);

        File.WriteAllText(FilePath, JsonSerializer.Serialize(new { filterHistorySize = 0 }));
        Assert.Equal(1, UiSettings.Load(FilePath).FilterHistorySize);
    }

    [Fact]
    public void SaveAndLoadKeepsDataEditorViewFields()
    {
        var settings = UiSettings.Load(FilePath);
        settings.SortViaOrderBy = false;
        settings.NumericPrimaryKeySort = "desc";
        settings.SortAppendModifier = "ctrl";
        settings.SubmitChangesImmediately = true;
        settings.DateTimeFormat = "yyyy/MM/dd HH:mm";
        settings.DateTimeWithZoneFormat = "yyyy/MM/dd HH:mm zzz";
        settings.TimeFormat = "HH.mm";
        settings.TimeWithZoneFormat = "HH.mm zzz";
        settings.DateFormat = "yyyy/MM/dd";
        settings.TimeZoneFormat = "zzz";
        settings.Save();

        var loaded = UiSettings.Load(FilePath);

        Assert.False(loaded.SortViaOrderBy);
        Assert.Equal("desc", loaded.NumericPrimaryKeySort);
        Assert.Equal("ctrl", loaded.SortAppendModifier);
        Assert.True(loaded.SubmitChangesImmediately);
        Assert.Equal("yyyy/MM/dd HH:mm", loaded.DateTimeFormat);
        Assert.Equal("yyyy/MM/dd HH:mm zzz", loaded.DateTimeWithZoneFormat);
        Assert.Equal("HH.mm", loaded.TimeFormat);
        Assert.Equal("HH.mm zzz", loaded.TimeWithZoneFormat);
        Assert.Equal("yyyy/MM/dd", loaded.DateFormat);
        Assert.Equal("zzz", loaded.TimeZoneFormat);
    }

    [Fact]
    public void DataEditorViewInvalidValuesNormalizeToDefaults()
    {
        File.WriteAllText(FilePath, JsonSerializer.Serialize(new
        {
            numericPrimaryKeySort = "sideways",
            sortAppendModifier = "meta",
            dateTimeFormat = "",
        }));

        var normalized = UiSettings.Load(FilePath);

        Assert.True(normalized.SortViaOrderBy);
        Assert.Equal("asc", normalized.NumericPrimaryKeySort);
        Assert.Equal("alt", normalized.SortAppendModifier);
        Assert.False(normalized.SubmitChangesImmediately);
        Assert.Equal("yyyy-MM-dd HH:mm:ss", normalized.DateTimeFormat);
    }

    [Fact]
    public void DataEditorViewDefaultsMatchCapture()
    {
        var settings = UiSettings.Load(FilePath);

        // 数据修改：立即提交更改关闭；为 JOIN 子句查询启用编辑、提交前 DML 预览开启。
        Assert.False(settings.SubmitChangesImmediately);
        Assert.True(settings.AllowEditJoinQueries);
        Assert.True(settings.ShowDmlPreviewBeforeJoinCommit);

        // URL 点击设置：安全链接、HTTP 链接、本地文件链接、缺协议假定 HTTP 四项默认全关。
        Assert.False(settings.OpenSecureLinks);
        Assert.False(settings.OpenHttpLinks);
        Assert.False(settings.OpenLocalFileLinks);
        Assert.False(settings.AssumeHttpWhenProtocolMissing);

        // 分页控件默认落网格底部（内部 slug；显示标签「网格底部(浮动)」由 i18n 资源提供）。
        Assert.Equal("gridBottom", settings.PagingControlPosition);

        // 时区未设置为空串：跟随系统，不被替换成系统时区名；显式存空回读仍是空串。
        Assert.Equal(string.Empty, settings.TimeZone);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(new { timeZone = string.Empty }));
        Assert.Equal(string.Empty, UiSettings.Load(FilePath).TimeZone);
    }

    [Fact]
    public void PolicyOverridesThemeAndNewFields()
    {
        File.WriteAllText(Path.Combine(_folder, "policy.json"), JsonSerializer.Serialize(new
        {
            locked = new Dictionary<string, string>
            {
                ["theme"] = "light",
                ["timeZone"] = "UTC",
                ["restoreSession"] = "false",
                ["gridRowHeight"] = "36",
                ["exportFormat"] = "insert",
            },
        }));

        var settings = UiSettings.Load(FilePath);
        var applied = PolicySettings.Load(_folder).Apply(settings);

        Assert.Equal("light", settings.ThemeMode);
        Assert.Equal("UTC", settings.TimeZone);
        Assert.False(settings.RestoreSession);
        Assert.Equal(36, settings.GridRowHeight);
        Assert.Equal("insert", settings.ExportFormat);
        Assert.Contains("主题", applied);
        Assert.Contains("默认时区", applied);
        Assert.Contains("恢复策略", applied);
    }
}
