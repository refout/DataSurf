using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Styling;

namespace DataSurf.Desktop.Shell;

internal sealed partial class SettingsWindow
{
    internal const string AppearancePageKey = "Appearance";
    internal const string EditorPageKey = "Editor";
    internal const string DataSourcesPageKey = "Data Sources";
    internal const string SqlExecutionPageKey = "SQL Execution";
    internal const string GridExportPageKey = "Grid & Export";
    internal const string KeymapPageKey = "Keymap";
    internal const string DiagnosticsPageKey = "Diagnostics";

    private static readonly SettingPage[] Pages =
    {
        new(AppearancePageKey, "Appearance", "palette",
            new[] { "主题", "颜色", "密度", "字号", "工具窗字体", "语言", "theme", "density", "font" },
            "主题、界面字号、密度与工具窗字体；主题切换即时预览，其余项按 Apply 生效。"),
        new(EditorPageKey, "Editor", "type",
            new[] { "字体", "字号", "行高", "连字", "光标", "折叠", "括号", "引号", "补全", "行号", "检查", "拼写", "editor" },
            "编辑器字体、光标、折叠与智能键；检查只做结构提示，不替代服务器执行。"),
        new(DataSourcesPageKey, "Data Sources", "database",
            new[] { "连接", "驱动目录", "schema", "方言", "解析作用域", "driver", "datasource" },
            "已保存的连接、驱动目录与默认 Schema / 方言；编辑跳转到连接对话框。"),
        new(SqlExecutionPageKey, "SQL Execution", "flash",
            new[] { "行数", "超时", "事务", "自动提交", "手动", "执行前确认", "limit", "timeout", "transaction" },
            "查询行数上限、连接与命令超时、事务控制与执行前确认。"),
        new(GridExportPageKey, "Grid & Export", "table",
            new[] { "行高", "网格", "值编辑器", "换行", "NULL", "二进制", "导出", "格式", "编码", "grid", "export" },
            "结果网格密度、值编辑器与 NULL / 二进制显示；新开的结果页立即使用这些值。"),
        new(KeymapPageKey, "Keymap", "key",
            new[] { "键位", "映射", "快捷键", "冲突", "恢复默认", "keymap", "shortcut" },
            "编辑器键位映射、可编辑键位表与冲突检测。"),
        new(DiagnosticsPageKey, "Diagnostics", "activity",
            new[] { "日志", "级别", "日志目录", "诊断导出", "时区", "恢复", "锁定", "策略", "配置包", "diagnostics" },
            "日志级别、独立日志目录、诊断导出、会话恢复与锁定来源汇总。"),
    };

    private void BuildNavigation()
    {
        _nav.Width = 240;
        _nav.Background = Palette.SurfaceAlt;
        _nav.BorderThickness = new Thickness(0);
        _nav.Padding = new Thickness(8, 4);
        _nav.ItemsSource = Pages;
        _nav.ItemTemplate = new FuncDataTemplate<SettingPage>((page, _) => new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Icons.View(page.Icon, 16, Palette.Muted),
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
                new Setter(ListBoxItem.MinHeightProperty, 32d),
                new Setter(ListBoxItem.PaddingProperty, new Thickness(12, 8)),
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
