using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;
using MenuGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 菜单项骨架：固定宽度图标列 + 标题列 + 独立右对齐快捷键列，项高按 DataGrip 的 24。
/// 从主菜单装配里拆出来，避免 ShellWindow.Menus.cs 越过 1000 行上限。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>菜单图标列固定方框边长（DIP）：有图标 / 无图标都占同一宽度，标题左缘对齐。</summary>
    internal const double MenuIconColumnSize = 16;

    /// <summary>标题列与快捷键列之间的水平间距（DIP）。</summary>
    private const double MenuHotkeyGap = 28;

    /// <summary>主菜单条目骨架最小宽度（DIP）：先把快捷键列的右基线撑稳。</summary>
    private const double MenuHeaderMinWidth = 224;

    /// <summary>骨架图标列在网格中的列序号。</summary>
    internal const int MenuIconColumnIndex = 0;

    /// <summary>骨架标题列在网格中的列序号。</summary>
    internal const int MenuTitleColumnIndex = 1;

    /// <summary>骨架快捷键列在网格中的列序号。</summary>
    internal const int MenuHotkeyColumnIndex = 2;

    /// <summary>
    /// 构造主菜单项骨架：三列网格（固定图标列 + 标题列 + 右对齐快捷键列）。
    /// 输入仍按「标题\tab快捷键」拼接（<see cref="Ui.Menu"/>），拆分后标题只放纯文案，
    /// 快捷键进独立列；无图标时图标列留同宽占位，保证同一菜单内标题左缘不被图标宽度推挤。
    /// </summary>
    internal static Control BuildMenuHeader(string header)
    {
        var (title, gesture) = SplitMenuHeader(header);

        var grid = new MenuGrid
        {
            MinWidth = MenuHeaderMinWidth,
            ColumnDefinitions = new ColumnDefinitions($"{MenuIconColumnSize},*,Auto"),
            Tag = "menu-header",
        };

        var iconBox = new Panel
        {
            Width = MenuIconColumnSize,
            Height = MenuIconColumnSize,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Tag = "menu-icon-column",
        };
        if (MenuIconFor(title) is { } iconName)
        {
            iconBox.Children.Add(Icons.View(iconName, Tokens.IconSize));
        }

        var titleBlock = new TextBlock
        {
            Text = title,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Tag = "menu-title",
        };
        MenuGrid.SetColumn(titleBlock, MenuTitleColumnIndex);

        grid.Children.Add(iconBox);
        grid.Children.Add(titleBlock);

        if (gesture.Length > 0)
        {
            var hotkey = new TextBlock
            {
                Text = gesture,
                Foreground = Palette.Faint,
                Margin = new Thickness(MenuHotkeyGap, 0, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Tag = "menu-hotkey",
            };
            MenuGrid.SetColumn(hotkey, MenuHotkeyColumnIndex);
            grid.Children.Add(hotkey);
        }

        return grid;
    }

    /// <summary>把「标题\tab快捷键」拆成纯标题与快捷键文案；没有制表符时快捷键为空。</summary>
    private static (string Title, string Gesture) SplitMenuHeader(string header)
    {
        var tab = header.IndexOf('\t', StringComparison.Ordinal);
        return tab < 0 ? (header, string.Empty) : (header[..tab], header[(tab + 1)..]);
    }

    /// <summary>
    /// 按统一骨架构造主菜单项：Header 为三列网格，项高 24。
    /// 供装配代码与直接构造的子菜单复用；开关属性（ToggleType / IsChecked / IsEnabled）由调用方补。
    /// </summary>
    internal static MenuItem CreateSkeletonMenuItem(string header)
    {
        return new MenuItem
        {
            Header = BuildMenuHeader(header),
            MinHeight = 24,
        };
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
        var item = CreateSkeletonMenuItem(header);
        item.Click += async (_, _) => await action();
        return item;
    }

    private MenuItem CheckItem(string header, Func<bool> isChecked, Action toggle)
    {
        var text = header + (isChecked() ? Ui.T("State On") : Ui.T("State Off"));
        var item = CreateSkeletonMenuItem(text);
        item.Click += (_, _) => toggle();
        return item;
    }
}
