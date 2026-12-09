using System.Globalization;
using Avalonia.Controls;
using Avalonia.VisualTree;
using MenuGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop.Shell.Chrome;

internal sealed partial class ShellWindow
{
    /// <summary>PARITY 取证用：结构树入口（自检侧读树选中态/缩进/行高）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal SchemaTree ParityTreeForTest => _tree;

    /// <summary>
    /// PARITY 取证回读：主菜单浮层全部条目的规格（层级、文案、行高、字号、图标、快捷键列）。
    /// 递归走产品装配出来的 <see cref="MenuFlyout"/> 条目，不另造菜单。
    /// </summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string ParityMenuSpecForTest()
    {
        var flyout = _menuButton?.Flyout as MenuFlyout;
        if (flyout is null)
        {
            return "MENU flyout=null";
        }

        var lines = new List<string>();
        CollectMenuEntries(flyout.Items, 0, lines);
        return lines.Count == 0 ? "MENU items=0" : string.Join("\n", lines);
    }

    private static void CollectMenuEntries(System.Collections.IEnumerable? items, int depth, List<string> lines)
    {
        if (items is null)
        {
            return;
        }

        foreach (var entry in items)
        {
            if (entry is not MenuItem item)
            {
                continue;
            }

            var (titleText, gesture, hotkeyColumn) = ReadMenuHeader(item.Header);
            var minHeight = FormatDouble(item.MinHeight);
            var fontSize = FormatDouble(item.FontSize);
            var hasIcon = MenuSkeletonHasIcon(item.Header) ? 1 : 0;
            lines.Add(
                $"depth={depth} header=[{titleText}] minHeight={minHeight} fontSize={fontSize} " +
                $"icon={hasIcon} gesture=[{gesture}] hotkeyColumn={(hotkeyColumn ? 1 : 0)}");
            CollectMenuEntries(item.Items, depth + 1, lines);
        }
    }

    /// <summary>
    /// 菜单项标题读法：新骨架是「标题 + 右对齐快捷键列」两列网格，
    /// 老骨架是「标题\tab快捷键」单串；两种都要能读出标题、快捷键与是否有独立列。
    /// </summary>
    private static (string Title, string Gesture, bool HotkeyColumn) ReadMenuHeader(object? header)
    {
        if (header is string raw)
        {
            var tab = raw.IndexOf('\t', StringComparison.Ordinal);
            return tab < 0
                ? (raw, string.Empty, false)
                : (raw[..tab], raw[(tab + 1)..], false);
        }

        if (header is MenuGrid grid)
        {
            var blocks = grid.Children.OfType<TextBlock>().ToArray();
            var title = blocks.Length > 0 ? blocks[0].Text ?? string.Empty : string.Empty;
            var hotkey = blocks.Length > 1 ? blocks[1].Text ?? string.Empty : string.Empty;
            return (title, hotkey, blocks.Length > 1);
        }

        return (header?.ToString() ?? string.Empty, string.Empty, false);
    }

    /// <summary>骨架图标列里是否放了图标控件（无图标时为同宽占位空列）。</summary>
    private static bool MenuSkeletonHasIcon(object? header)
    {
        if (header is not MenuGrid grid)
        {
            return false;
        }

        var iconBox = grid.Children.OfType<Panel>()
            .FirstOrDefault(static panel => string.Equals(panel.Tag as string, "menu-icon-column", StringComparison.Ordinal));
        return iconBox?.Children.Count > 0;
    }

    /// <summary>PARITY 取证回读：状态栏右侧分段的可见性与外边距（右对齐位置判据）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string ParityStatusRightForTest()
    {
        var breadcrumbMargin = _breadcrumb.Margin;
        var rightPanel = this.GetVisualDescendants().OfType<StackPanel>()
            .FirstOrDefault(sp => sp.Children.Contains(_infoLabel));
        var bar = rightPanel?.Parent as DockPanel;
        var barRight = bar?.Margin.Right;
        return string.Join(
            "\n",
            [
                $"infoLabelVisible={_infoLabel.IsVisible} text=[{_infoLabel.Text}]",
                $"breadcrumbVisible={_breadcrumb.IsVisible} text=[{_breadcrumb.Text}] " +
                $"breadcrumbMarginRight={breadcrumbMargin.Right.ToString("F1", CultureInfo.InvariantCulture)}",
                $"barMarginRight={(barRight is null ? "-" : barRight.Value.ToString("F1", CultureInfo.InvariantCulture))}",
                $"readOnlyVisible={_readOnly.IsVisible}",
            ]);
    }

    /// <summary>PARITY 取证回读：主工具条图标按钮数量与图标内容尺寸（DIP）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string ParityToolbarIconSpecForTest()
    {
        if (_toolbarBorder?.Child is not { } root)
        {
            return "TOOLBAR root=null";
        }

        var buttons = root.GetVisualDescendants().OfType<Button>().ToArray();
        var lines = new List<string> { $"buttons={buttons.Length}" };
        foreach (var button in buttons)
        {
            var icon = button.Content as Control;
            var width = icon is null ? "-" : FormatDouble(icon.DesiredSize.Width);
            var height = icon is null ? "-" : FormatDouble(icon.DesiredSize.Height);
            lines.Add($"icon=[{button.Content?.GetType().Name}] desired={width}x{height}");
        }

        return string.Join("\n", lines);
    }

    private static string FormatDouble(double value) =>
        double.IsNaN(value)
            ? "inherit"
            : value.ToString("F1", CultureInfo.InvariantCulture);
}
