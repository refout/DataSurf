using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Styling;

namespace DataSurf.Desktop.Shell;

internal sealed partial class SettingsWindow
{
    internal const string AppearancePageKey = "外观";
    internal const string EditorPageKey = "编辑器";
    internal const string DataSourcesPageKey = "数据源";
    internal const string SqlExecutionPageKey = "SQL 执行";
    internal const string GridExportPageKey = "网格与导出";
    internal const string KeymapPageKey = "快捷键";
    internal const string DiagnosticsPageKey = "诊断";

    private static readonly SettingPage[] Pages =
    {
        new(AppearancePageKey, "外观", "palette",
            new[] { "主题", "颜色", "密度", "字号", "语言", "theme", "density" },
            "主题、密度与界面语言；主题切换即时预览，其余项按 Apply 生效。"),
        new(EditorPageKey, "编辑器", "type",
            new[] { "字体", "字号", "行号", "检查", "拼写", "editor" },
            "编辑器字号、行号与输入检查；检查只做结构提示，不替代服务器执行。"),
        new(DataSourcesPageKey, "数据源", "database",
            new[] { "连接", "驱动", "数据源", "driver", "datasource" },
            "已保存的连接与驱动；编辑跳转到连接对话框，嵌入页由数据源模块提供。"),
        new(SqlExecutionPageKey, "SQL 执行", "flash",
            new[] { "行数", "超时", "连接超时", "命令超时", "执行", "limit", "timeout" },
            "查询行数上限与连接、命令超时。"),
        new(GridExportPageKey, "网格与导出", "table",
            new[] { "行高", "网格", "导出", "格式", "编码", "grid", "export" },
            "结果网格密度与默认导出格式；新开的结果页立即使用这些值。"),
        new(KeymapPageKey, "快捷键", "key",
            new[] { "键位", "映射", "快捷键", "keymap", "shortcut" },
            "编辑器键位映射与常用快捷键清单。"),
        new(DiagnosticsPageKey, "诊断", "activity",
            new[] { "日志", "级别", "时区", "恢复", "锁定", "策略", "配置包", "diagnostics" },
            "日志级别、会话恢复、配置目录与锁定来源汇总。"),
    };

    private void BuildNavigation()
    {
        _nav.Width = 196;
        _nav.Background = Palette.SurfaceAlt;
        _nav.BorderThickness = new Thickness(0);
        _nav.Padding = new Thickness(8, 10);
        _nav.ItemsSource = Pages;
        _nav.ItemTemplate = new FuncDataTemplate<SettingPage>((page, _) => new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Icons.View(page.Icon, 14, Palette.Muted),
                new TextBlock
                {
                    Text = page.Title,
                    FontSize = 12,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            },
        }, supportsRecycling: true);
        _nav.Styles.Add(new Style(x => x.OfType<ListBoxItem>())
        {
            Setters =
            {
                new Setter(ListBoxItem.MinHeightProperty, 30d),
                new Setter(ListBoxItem.PaddingProperty, new Thickness(10, 0)),
                new Setter(Avalonia.Controls.Primitives.TemplatedControl.FontSizeProperty, 12d),
            },
        });
        _nav.SelectionChanged += (_, _) =>
        {
            if (_nav.SelectedItem is SettingPage page)
            {
                ShowPage(page.Key);
            }
        };
        _nav.SelectedIndex = 0;
    }

    /// <summary>左侧树节点目录：标题、图标、搜索关键词与页说明。</summary>
    internal sealed record SettingPage(string Key, string Title, string Icon, string[] Keywords, string Description);
}
