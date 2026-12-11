using Avalonia.Controls;
using DataSurf.Core.Diagnostics;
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

    /// <summary>自检钩子：全局恢复默认；confirmed=false 模拟确认框取消，草稿与设置保持不变。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ResetAllSettingsForTest(bool confirmed)
    {
        if (!confirmed)
        {
            return;
        }

        ResetAllSettings();
    }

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

    /// <summary>自检钩子：按口径选中日志级别档并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetDiagnosticsLogLevelForTest(string level)
    {
        if (_host.MigratedPage<DiagnosticsPage>(DiagnosticsPageKey) is { } page)
        {
            page.SetLogLevelForTest(level);
        }
    }

    /// <summary>自检钩子：写入日志目录并按同一口径同步进草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetDiagnosticsLogDirectoryForTest(string directory)
    {
        if (_host.MigratedPage<DiagnosticsPage>(DiagnosticsPageKey) is { } page)
        {
            page.SetLogDirectoryForTest(directory);
        }
    }

    /// <summary>自检钩子：暴露日志目录文本框，供无头回读控件文本；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal TextBox? DiagnosticsLogDirectoryFieldForTest =>
        _host.MigratedPage<DiagnosticsPage>(DiagnosticsPageKey)?.LogDirectoryField;

    /// <summary>自检钩子：导出诊断快照到指定路径并返回结果；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal DiagnosticsResult ExportDiagnosticsToForTest(string targetPath) =>
        _host.MigratedPage<DiagnosticsPage>(DiagnosticsPageKey) switch
        {
            null => throw new InvalidOperationException("Diagnostics page is not migrated."),
            { } page => page.ExportToForTest(targetPath),
        };

    /// <summary>自检钩子：写入编辑器字体族并按同一口径同步进草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetEditorFontFamilyForTest(string family)
    {
        _editorFontFamily.Text = family;
        SyncEditorFontFamilyForTest();
    }

    /// <summary>自检钩子：选中编辑器字号档并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetEditorFontSizeForTest(int points) => _editorFontSize.SelectedIndex = Math.Clamp(points - 12, 0, 3);

    /// <summary>自检钩子：选中行高倍率档并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetEditorLineHeightForTest(double height) => _editorLineHeight.SelectedIndex = LineHeightIndex(height);

    /// <summary>自检钩子：选中 Tab 宽度档并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetEditorTabWidthForTest(int width) => _editorTabWidth.SelectedIndex = TabWidthIndex(width);

    /// <summary>自检钩子：切换软换行开关并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetEditorSoftWrapForTest(bool on) => _editorSoftWrap.IsChecked = on;

    /// <summary>自检钩子：切换空白字符显示开关并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetEditorShowWhitespaceForTest(bool on) => _editorShowWhitespace.IsChecked = on;

    /// <summary>自检钩子：切换连字开关并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetEditorLigaturesForTest(bool on) => _editorLigatures.IsChecked = on;

    /// <summary>自检钩子：选中光标样式并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetEditorCursorStyleForTest(string style) => _editorCursorStyle.SelectedIndex = CursorStyleIndex(style);

    /// <summary>自检钩子：切换光标闪烁开关并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetEditorCursorBlinkForTest(bool on) => _editorCursorBlink.IsChecked = on;

    /// <summary>自检钩子：切换代码折叠开关并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetEditorFoldingForTest(bool on) => _editorFolding.IsChecked = on;

    /// <summary>自检钩子：切换自动补全开关并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetEditorSmartCompletionForTest(bool on) => _editorSmartCompletion.IsChecked = on;

    /// <summary>自检钩子：切换自动闭合括号开关并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetEditorSmartBracketsForTest(bool on) => _editorSmartBrackets.IsChecked = on;

    /// <summary>自检钩子：切换自动闭合引号开关并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetEditorSmartQuotesForTest(bool on) => _editorSmartQuotes.IsChecked = on;

    /// <summary>自检钩子：按口径选中网格行高并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetGridRowHeightForTest(int px) => _gridRowHeight.SelectedIndex = GridHeightIndex(px);

    /// <summary>自检钩子：按口径选中网格字号并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetGridFontSizeForTest(int px) => _gridFontSize.SelectedIndex = Math.Clamp(px - 11, 0, 3);

    /// <summary>自检钩子：切换值编辑器自动换行开关并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetValueEditorWrapForTest(bool on) => _valueEditorWrap.IsChecked = on;

    /// <summary>自检钩子：按口径选中值编辑器最大行数并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetValueEditorMaxLinesForTest(int lines) => _valueEditorMaxLines.SelectedIndex = MaxLinesIndex(lines);

    /// <summary>自检钩子：写入 NULL 显示文本并按同一口径同步进草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetNullDisplayForTest(string text)
    {
        _nullDisplay.Text = text;
        SyncNullDisplayForTest();
    }

    /// <summary>自检钩子：按口径选中二进制显示方式并回写草稿；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetBinaryDisplayForTest(string value) => _binaryDisplay.SelectedIndex = BinaryIndex(value);

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool IsDarkForTest => Palette.IsDark;

    /// <summary>自检回读：页面标题字号（DIP，外壳固定常量，不挂 IDE 缩放槽）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal double PageTitleFontSizeForTest => _pageTitle.FontSize;

    /// <summary>自检回读：页面描述字号（DIP，外壳固定常量，不挂 IDE 缩放槽）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal double PageDescriptionFontSizeForTest => _pageDescription.FontSize;

    /// <summary>自检回读：导航搜索框字号（DIP，外壳固定常量，不挂 IDE 缩放槽）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal double NavSearchFontSizeForTest => _navSearch.FontSize;

    // ---- Database（数据源）页自检接缝：产品代码不得调用 ----

    /// <summary>自检钩子：写入驱动目录文本框并按同一口径同步进草稿；产品代码不得调用。</summary>
    internal void SetDriverDirectoryForTest(string directory)
    {
        _driverDirectoryBox!.Text = directory;
        SyncDriverDirectoryForTest();
    }

    /// <summary>自检钩子：写入默认 Schema 文本框并按同一口径同步进草稿；产品代码不得调用。</summary>
    internal void SetDefaultSchemaForTest(string schema)
    {
        _defaultSchemaBox!.Text = schema;
        SyncDefaultSchemaForTest();
    }

    /// <summary>自检钩子：按口径选中默认方言档并回写草稿；产品代码不得调用。</summary>
    internal void SetDefaultDialectForTest(string dialect) =>
        _dialectBox!.SelectedIndex = DialectIndex(dialect);

    /// <summary>自检钩子：写入解析作用域文本框并按同一口径同步进草稿；产品代码不得调用。</summary>
    internal void SetSchemaSearchPathForTest(string path)
    {
        _searchPathBox!.Text = path;
        SyncSchemaSearchPathForTest();
    }

    /// <summary>自检钩子：暴露驱动目录文本框，供无头回读控件文本；产品代码不得调用。</summary>
    internal TextBox? DriverDirectoryFieldForTest => _driverDirectoryBox;

    /// <summary>自检钩子：暴露默认 Schema 文本框，供无头回读控件文本；产品代码不得调用。</summary>
    internal TextBox? DefaultSchemaFieldForTest => _defaultSchemaBox;

    /// <summary>自检钩子：暴露默认方言下拉，供无头回读选中档；产品代码不得调用。</summary>
    internal ComboBox? DefaultDialectFieldForTest => _dialectBox;

    /// <summary>自检钩子：暴露解析作用域文本框，供无头回读控件文本；产品代码不得调用。</summary>
    internal TextBox? SchemaSearchPathFieldForTest => _searchPathBox;

}
