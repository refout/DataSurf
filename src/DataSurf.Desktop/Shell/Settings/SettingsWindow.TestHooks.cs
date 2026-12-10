using Avalonia.Controls;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Settings.Pages;

namespace DataSurf.Desktop.Shell.Settings;

internal sealed partial class SettingsWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal int NodeCountForTest => _nav.ItemsSource is IReadOnlyList<SettingPage> pages ? pages.Count : 0;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int LockedCountForTest => SettingLocks.Sources(_policy).Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int SearchResultCountForTest => SettingsSearch.Matches(_host.Entries, _searchQuery).Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool HasPendingChangesForTest => _dirty;

    // 仅供测试/自检使用：产品代码不得调用。
    internal string ThemeModeForTest => _draft.ThemeMode;

    // 仅供测试/自检使用：产品代码不得调用。
    internal Draft DraftForTest => _draft;

    // 仅供测试/自检使用：产品代码不得调用。
    internal UiSettings SettingsForTest => _settings;

    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<SettingEntry> EntriesForTest => _host.Entries;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SelectPageForTest(string name)
    {
        var page = Pages.FirstOrDefault(item => item.Key == name);
        if (page is not null)
        {
            ShowPage(page.Key);
        }
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetSearchQueryForTest(string query)
    {
        _navSearch.Text = query;
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool ApplyForTest()
    {
        CommitDraft();
        return _settings.LastError is null;
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ResetCurrentPageForTest() => ResetCurrentPage();

    // 仅供测试/自检使用：产品代码不得调用。
    internal string LockSummaryForTest => SettingLocks.Describe(_policy);

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetThemeModeForTest(string mode)
    {
        if (_host.MigratedPage<AppearancePage>(AppearancePageKey) is { } appearance)
        {
            appearance.SetThemeModeForTest(mode);
        }
    }

    /// <summary>自检钩子：外观页缩放下拉；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal ComboBox? IdeZoomFieldForTest => _host.MigratedPage<AppearancePage>(AppearancePageKey)?.ZoomField;

    /// <summary>自检钩子：按口径选中缩放档并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetIdeZoomForTest(int percent)
    {
        if (_host.MigratedPage<AppearancePage>(AppearancePageKey) is { } appearance)
        {
            appearance.SetZoomForTest(percent);
        }
    }

    /// <summary>自检钩子：按口径选中界面字号档并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetUiFontSizeForTest(double size)
    {
        if (_host.MigratedPage<AppearancePage>(AppearancePageKey) is { } appearance)
        {
            appearance.SetUiFontSizeForTest(size);
        }
    }

    /// <summary>自检钩子：写入工具窗字体并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetToolWindowFontForTest(string font)
    {
        if (_host.MigratedPage<AppearancePage>(AppearancePageKey) is { } appearance)
        {
            appearance.SetToolWindowFontForTest(font);
        }
    }

    /// <summary>自检钩子：暴露工具窗字体文本框，供无头回读控件文本；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal TextBox? ToolWindowFontFieldForTest =>
        _host.MigratedPage<AppearancePage>(AppearancePageKey)?.ToolWindowFontField;

    /// <summary>自检钩子：按口径选中界面语言并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetLanguageForTest(string code)
    {
        if (_host.MigratedPage<AppearancePage>(AppearancePageKey) is { } appearance)
        {
            appearance.SetLanguageForTest(code);
        }
    }

    /// <summary>自检钩子：按行高口径选中紧凑度档并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetDensityForTest(int rowHeight)
    {
        if (_host.MigratedPage<AppearancePage>(AppearancePageKey) is { } appearance)
        {
            appearance.SetDensityForTest(rowHeight);
        }
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool IsDarkForTest => Palette.IsDark;

}
