using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;
using MenuGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 菜单项骨架：标题 + 右对齐快捷键列 + 语义图标，项高按 DataGrip 的 24。
/// 从主菜单装配里拆出来，避免 ShellWindow.Menus.cs 越过 1000 行上限。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>
    /// 菜单项统一骨架：左标题、右独立快捷键列。
    /// 快捷键不再拼进标题文案，同一菜单内各行快捷键贴同一条右基线；
    /// 网格宽度给足 224，标题再长也先把快捷键列的位置撑稳。
    /// </summary>
    private static Control BuildMenuHeader(string header)
    {
        var tab = header.IndexOf('\t', StringComparison.Ordinal);
        var title = tab < 0 ? header : header[..tab];
        var gesture = tab < 0 ? string.Empty : header[(tab + 1)..];

        var grid = new MenuGrid
        {
            MinWidth = 224,
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
        };
        grid.Children.Add(new TextBlock
        {
            Text = title,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });

        if (gesture.Length > 0)
        {
            var hotkey = new TextBlock
            {
                Text = gesture,
                Foreground = Palette.Faint,
                Margin = new Thickness(28, 0, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
            };
            MenuGrid.SetColumn(hotkey, 1);
            grid.Children.Add(hotkey);
        }

        return grid;
    }

    /// <summary>
    /// 按菜单项文案挑图标。只认命令语义里最稳的那批关键词；
    /// 没命中的保持空图标，DataGrip 也有整列空图标的分隔段，不硬凑。
    /// </summary>
    private static string? MenuIconFor(string title)
    {
        (string Keyword, string Icon)[] rules =
        [
            ("文件", "file-text"), ("File", "file-text"),
            ("视图", "view"), ("View", "view"),
            ("导航", "chevron-right"), ("Navigate", "chevron-right"),
            ("数据源", "database"), ("工具", "settings"), ("Tools", "settings"),
            ("新建", "plus"), ("New", "plus"),
            ("打开", "folder"), ("Open", "folder"),
            ("保存", "save"), ("Save", "save"),
            ("导出", "download"), ("Export", "download"),
            ("复制", "copy"), ("Copy", "copy"),
            ("删除", "trash"), ("Delete", "trash"), ("Drop", "trash"),
            ("关闭", "close"), ("Close", "close"),
            ("查找", "search"), ("搜索", "search"), ("Find", "search"), ("Search", "search"),
            ("设置", "settings"), ("Settings", "settings"),
            ("历史", "history"), ("History", "history"),
            ("刷新", "refresh"), ("重新载入", "refresh"), ("Reload", "refresh"), ("Refresh", "refresh"),
            ("数据库", "database"), ("Data Source", "database"),
            ("控制台", "terminal"), ("Console", "terminal"),
            ("运行", "play"), ("Run", "play"), ("Execute", "play"), ("执行", "play"),
            ("停止", "stop"), ("Stop", "stop"),
            ("撤销", "undo"), ("Undo", "undo"),
            ("重做", "redo"), ("Redo", "redo"),
            ("筛选", "filter"), ("Filter", "filter"),
            ("书签", "key"), ("Bookmark", "key"),
            ("编辑", "edit"), ("Edit", "edit"),
            ("帮助", "help"), ("Help", "help"),
        ];

        foreach (var (keyword, icon) in rules)
        {
            if (title.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                return icon;
            }
        }

        return null;
    }

    private MenuItem Item(string header, Func<Task> action)
    {
        var item = new MenuItem
        {
            Header = BuildMenuHeader(header),
            MinHeight = 24,
        };
        if (MenuIconFor(header.Split('\t')[0]) is { } icon)
        {
            item.Icon = Icons.View(icon, 14);
        }

        item.Click += async (_, _) => await action();
        return item;
    }

    private MenuItem CheckItem(string header, Func<bool> isChecked, Action toggle)
    {
        var text = header + (isChecked() ? Ui.T("State On") : Ui.T("State Off"));
        var item = new MenuItem
        {
            Header = BuildMenuHeader(text),
            MinHeight = 24,
        };
        if (MenuIconFor(header) is { } icon)
        {
            item.Icon = Icons.View(icon, 14);
        }

        item.Click += (_, _) => toggle();
        return item;
    }
}
