using DataSurf.Core.Localization;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Settings;
using DataSurf.Desktop.Shell.Settings.Models;

namespace DataSurf.Ui.Tests;

public sealed class SettingsWindowTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ds-settings-" + Guid.NewGuid().ToString("N")[..8]);

    private static readonly SettingsWindow.SettingPage[] Pages =
    {
        new("外观", "外观", "palette", new[] { "主题", "颜色" }, "外观页"),
        new("SQL 执行", "SQL 执行", "flash", new[] { "超时", "limit" }, "执行页"),
        new("网格与导出", "网格与导出", "table", new[] { "导出", "格式" }, "网格页"),
    };

    private static readonly SettingsWindow.SettingEntry[] Entries =
    {
        new("外观", "主题", new[] { "theme" }, null!, null!),
        new("SQL 执行", "连接超时", new[] { "connect", "timeout" }, null!, null!),
        new("网格与导出", "默认格式", new[] { "export", "format" }, null!, null!),
    };

    [Fact]
    public void SearchEmptyQueryKeepsAllPages()
    {
        var filtered = SettingsSearch.FilterPages(Pages, Entries, string.Empty);
        Assert.Equal(Pages.Length, filtered.Count);
    }

    [Fact]
    public void SearchMatchesPageTitle()
    {
        var filtered = SettingsSearch.FilterPages(Pages, Entries, "外观");
        Assert.Single(filtered);
        Assert.Equal("外观", filtered[0].Key);
    }

    [Fact]
    public void SearchMatchesEntryKeywordsAndKeepsOwningPage()
    {
        var filtered = SettingsSearch.FilterPages(Pages, Entries, "timeout");
        Assert.Single(filtered);
        Assert.Equal("SQL 执行", filtered[0].Key);

        var matches = SettingsSearch.Matches(Entries, "连接超时");
        Assert.Single(matches);
        Assert.Equal("SQL 执行", matches[0].PageKey);
    }

    [Fact]
    public void SearchNoMatchReturnsNoPages()
    {
        var filtered = SettingsSearch.FilterPages(Pages, Entries, "zzz-no-match");
        Assert.Empty(filtered);
        Assert.Empty(SettingsSearch.Matches(Entries, "zzz-no-match"));
    }

    [Fact]
    public void DraftRoundTripPreservesValues()
    {
        var settings = new UiSettings(Path.Combine(_folder, "ui.json"))
        {
            ThemeMode = "light",
            EditorFontSize = 14,
            ShowLineNumbers = false,
            CheckErrors = false,
            CheckWarnings = true,
            DefaultRowLimit = 1000,
            ConnectTimeoutSeconds = 30,
            CommandTimeoutSeconds = 60,
            GridRowHeight = 32,
            GridFontSize = 13,
            ExportFormat = "json",
            ExportEncoding = "utf-16",
            Keymap = "idea",
            LogLevel = "warn",
            RestoreSession = false,
            TimeZone = "UTC",
            Language = "zh-CN",
            FilterHistorySize = 20,
        };

        var draft = Draft.Capture(settings);
        var restored = new UiSettings(Path.Combine(_folder, "restored.json"));
        Draft.ApplyTo(restored, draft);

        Assert.Equal("light", restored.ThemeMode);
        Assert.False(restored.DarkTheme);
        Assert.Equal(14, restored.EditorFontSize);
        Assert.False(restored.ShowLineNumbers);
        Assert.False(restored.CheckErrors);
        Assert.True(restored.CheckWarnings);
        Assert.Equal(1000, restored.DefaultRowLimit);
        Assert.Equal(30, restored.ConnectTimeoutSeconds);
        Assert.Equal(60, restored.CommandTimeoutSeconds);
        Assert.Equal(32, restored.GridRowHeight);
        Assert.Equal(13, restored.GridFontSize);
        Assert.Equal("json", restored.ExportFormat);
        Assert.Equal("utf-16", restored.ExportEncoding);
        Assert.Equal("idea", restored.Keymap);
        Assert.Equal("warn", restored.LogLevel);
        Assert.False(restored.RestoreSession);
        Assert.Equal("UTC", restored.TimeZone);
        Assert.Equal(20, restored.FilterHistorySize);
    }

    [Fact]
    public void ResetGridPageRestoresFilterHistoryDefault()
    {
        var settings = new UiSettings(Path.Combine(_folder, "ui.json"))
        {
            FilterHistorySize = 50,
        };

        var draft = Draft.Capture(settings);
        SettingsWindow.RestorePageDefaults(draft, SettingsWindow.GridExportPageKey);

        Assert.Equal(10, draft.FilterHistorySize);
    }

    [Fact]
    public void DraftRoundTripKeepsPagingDefaults()
    {
        var settings = new UiSettings(Path.Combine(_folder, "paging.json"))
        {
            PagingControlPosition = "editorToolbar",
            DefaultPageSize = 250,
        };

        var draft = Draft.Capture(settings);
        var restored = new UiSettings(Path.Combine(_folder, "paging-restored.json"));
        Draft.ApplyTo(restored, draft);

        Assert.Equal("editorToolbar", restored.PagingControlPosition);
        Assert.Equal(250, restored.DefaultPageSize);
    }

    [Fact]
    public void ResetAppearancePersistsDefaultsAfterApply()
    {
        Directory.CreateDirectory(_folder);
        var path = Path.Combine(_folder, "ui.json");
        var settings = new UiSettings(path)
        {
            ThemeMode = "light",
            UiFontSize = 16,
            Language = Languages.EnUs,
            GridRowHeight = 36,
        };
        settings.Save();

        var draft = Draft.Capture(settings);
        SettingsWindow.RestorePageDefaults(draft, SettingsWindow.AppearancePageKey);
        Assert.Equal("dark", draft.ThemeMode);
        Assert.Equal(12, draft.UiFontSize, 3);

        Draft.ApplyTo(settings, draft);
        settings.Save();
        var reloaded = UiSettings.Load(path);

        Assert.Equal("dark", reloaded.ThemeMode);
        Assert.Equal(12, reloaded.UiFontSize, 3);
        Assert.Equal(Languages.ZhCn, reloaded.Language);
        Assert.Equal(28, reloaded.GridRowHeight);
    }

    [Fact]
    public void MissingPolicyReportsNoLockSourceData()
    {
        Directory.CreateDirectory(_folder);
        var policy = PolicySettings.Load(_folder);
        Assert.Empty(SettingLocks.Sources(policy));
        Assert.Equal("无锁定来源数据", SettingLocks.Describe(policy));
    }

    [Fact]
    public void PolicyLocksAreTaggedWithPolicySource()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(
            Path.Combine(_folder, "policy.json"),
            "{\"locked\":{\"theme\":\"light\",\"logLevel\":\"warn\"}}");

        var policy = PolicySettings.Load(_folder);
        var sources = SettingLocks.Sources(policy);
        Assert.Equal(2, sources.Count);
        Assert.Equal("策略", sources["theme"]);
        Assert.Equal("策略", sources["logLevel"]);
        Assert.Contains("策略锁定", SettingLocks.Describe(policy));
    }

    [Fact]
    public void DraftRoundTripPreservesDataEditorViewFields()
    {
        var settings = new UiSettings(Path.Combine(_folder, "ui.json"))
        {
            SortViaOrderBy = false,
            NumericPrimaryKeySort = "desc",
            SortAppendModifier = "shift",
            SubmitChangesImmediately = true,
            AllowEditJoinQueries = false,
            ShowDmlPreviewBeforeJoinCommit = false,
            OpenSecureLinks = true,
            OpenHttpLinks = true,
            OpenLocalFileLinks = true,
            AssumeHttpWhenProtocolMissing = true,
            DateTimeFormat = "yyyy/MM/dd",
            DateTimeWithZoneFormat = "yyyy/MM/dd zzz",
            TimeFormat = "HH.mm",
            TimeWithZoneFormat = "HH.mm zzz",
            DateFormat = "dd-MM-yyyy",
            TimeZoneFormat = "zzz",
        };

        var draft = Draft.Capture(settings);
        var restored = new UiSettings(Path.Combine(_folder, "restored.json"));
        Draft.ApplyTo(restored, draft);

        Assert.False(restored.SortViaOrderBy);
        Assert.Equal("desc", restored.NumericPrimaryKeySort);
        Assert.Equal("shift", restored.SortAppendModifier);
        Assert.True(restored.SubmitChangesImmediately);
        Assert.False(restored.AllowEditJoinQueries);
        Assert.False(restored.ShowDmlPreviewBeforeJoinCommit);
        Assert.True(restored.OpenSecureLinks);
        Assert.True(restored.OpenHttpLinks);
        Assert.True(restored.OpenLocalFileLinks);
        Assert.True(restored.AssumeHttpWhenProtocolMissing);
        Assert.Equal("yyyy/MM/dd", restored.DateTimeFormat);
        Assert.Equal("yyyy/MM/dd zzz", restored.DateTimeWithZoneFormat);
        Assert.Equal("HH.mm", restored.TimeFormat);
        Assert.Equal("HH.mm zzz", restored.TimeWithZoneFormat);
        Assert.Equal("dd-MM-yyyy", restored.DateFormat);
        Assert.Equal("zzz", restored.TimeZoneFormat);
    }

    [Fact]
    public void ResetGridExportRestoresDataEditorViewDefaults()
    {
        var settings = new UiSettings(Path.Combine(_folder, "ui.json"))
        {
            SortViaOrderBy = false,
            NumericPrimaryKeySort = "desc",
            SortAppendModifier = "ctrl",
            SubmitChangesImmediately = true,
            AllowEditJoinQueries = false,
            ShowDmlPreviewBeforeJoinCommit = false,
            OpenSecureLinks = true,
            OpenHttpLinks = true,
            OpenLocalFileLinks = true,
            AssumeHttpWhenProtocolMissing = true,
            PagingControlPosition = "editorToolbar",
            DateTimeFormat = "yyyy/MM/dd",
        };

        var draft = Draft.Capture(settings);
        SettingsWindow.RestorePageDefaults(draft, SettingsWindow.GridExportPageKey);

        Assert.True(draft.SortViaOrderBy);
        Assert.Equal("asc", draft.NumericPrimaryKeySort);
        Assert.Equal("alt", draft.SortAppendModifier);
        Assert.False(draft.SubmitChangesImmediately);
        Assert.True(draft.AllowEditJoinQueries);
        Assert.True(draft.ShowDmlPreviewBeforeJoinCommit);
        Assert.False(draft.OpenSecureLinks);
        Assert.False(draft.OpenHttpLinks);
        Assert.False(draft.OpenLocalFileLinks);
        Assert.False(draft.AssumeHttpWhenProtocolMissing);
        Assert.Equal("gridBottom", draft.PagingControlPosition);
        Assert.Equal("yyyy-MM-dd HH:mm:ss", draft.DateTimeFormat);
    }

    [Fact]
    public void ResetDiagnosticsRestoresEmptyTimeZone()
    {
        var settings = new UiSettings(Path.Combine(_folder, "ui.json"))
        {
            TimeZone = "Asia/Tokyo",
        };

        var draft = Draft.Capture(settings);
        SettingsWindow.RestorePageDefaults(draft, SettingsWindow.DiagnosticsPageKey);

        Assert.Equal(string.Empty, draft.TimeZone);
    }

    [Fact]
    public void FreshDraftPagingPositionDefaultsToGridBottom()
    {
        var draft = new Draft();

        Assert.Equal("gridBottom", draft.PagingControlPosition);
    }

    [Fact]
    public void PolicyReassertsLockedValueAfterDraftApply()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(
            Path.Combine(_folder, "policy.json"),
            "{\"locked\":{\"logLevel\":\"error\"}}");

        var settings = new UiSettings(Path.Combine(_folder, "ui.json"));
        var draft = Draft.Capture(settings);
        draft.LogLevel = "debug";
        Draft.ApplyTo(settings, draft);
        PolicySettings.Load(_folder).Apply(settings);

        Assert.Equal("error", settings.LogLevel);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }
}
