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

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool IsDarkForTest => Palette.IsDark;

}
