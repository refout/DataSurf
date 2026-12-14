using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.VisualTree;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema.Tree;

internal sealed partial class SchemaTree
{
    /// <summary>自检用：按当前缩放口径造一个叶子节点，回读行高与标签字号；不挂进树。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal TreeViewItem DebugNodeForTest(string text) => Node(text, Palette.Text, "table");

    /// <summary>自检：先激活顶层窗口再聚焦树，回读焦点是否落在树本体或其子元素上。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool FocusTreeAndReportForTest()
    {
        var topLevel = TopLevel.GetTopLevel(_view);
        if (topLevel is Window window)
        {
            window.Activate();
        }

        _view.Focus();
        var focused = topLevel?.FocusManager?.GetFocusedElement();
        return focused is Control control &&
               (ReferenceEquals(control, _view) || control.FindAncestorOfType<TreeView>() is not null);
    }

    /// <summary>自检用：取对象 DDL 正文。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Task<string?> DdlForTestAsync(ObjectRef reference, IDbSession session) =>
        SchemaDefinition.GetAsync(
            session,
            reference.Container,
            reference.Name,
            reference.Kind,
            CancellationToken.None);

    /// <summary>自检用：取对象依赖条目。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Task<IReadOnlyList<DependencyEntry>> DependenciesForTestAsync(ObjectRef reference, IDbSession session) =>
        SchemaDependencies.LoadAsync(
            session,
            reference.Container,
            reference.Name,
            reference.Kind,
            CancellationToken.None);

    /// <summary>显示全部模式用的入口；隐藏集合为空时等价于刷新。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ClearHiddenForTest() => _hiddenChanged?.Invoke(Array.Empty<string>());

    /// <summary>自检用：按名字找根层的已保存连接节点。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal TreeViewItem? SavedNodeForTest(string name) =>
        _view.Items.OfType<TreeViewItem>().FirstOrDefault(
            node => node.Tag is SavedConnection saved
                    && saved.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>自检用：回读数据源行的 N/M 筛选徽标文本。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string? FilterBadgeTextForTest(string name)
    {
        var node = SavedNodeForTest(name);
        return node is not null && _filterBadges.TryGetValue(node, out var badge) ? badge.Badge.Text : null;
    }

    /// <summary>自检用：回读数据源行徽标按钮，供浮层定位锚点。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Button? FilterBadgeAnchorForTest(string name)
    {
        var node = SavedNodeForTest(name);
        return node is not null && _filterBadges.TryGetValue(node, out var badge) ? badge.Anchor : null;
    }

    /// <summary>自检用：走一遍菜单同款装配与派发逻辑，回读送出的 DDL 正文。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task OpenDdlInConsoleForTestAsync(ObjectRef reference, IDbSession session) =>
        await OpenDdlInConsoleAsync(reference, session);

    /// <summary>自检用：列出对象右键菜单的全部文案，核对动作确实挂出。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<string> ObjectMenuHeadersForTest(ObjectRef reference, IDbSession session)
    {
        var menu = BuildObjectMenu(reference, session);
        PopulateObjectMenu(menu, reference, session);
        var headers = new List<string>();
        CollectHeaders(menu.Items);
        return headers;

        void CollectHeaders(System.Collections.IEnumerable menuItems)
        {
            foreach (var entry in menuItems)
            {
                if (entry is MenuItem item)
                {
                    headers.Add(item.Header?.ToString() ?? string.Empty);
                    CollectHeaders(item.Items);
                }
            }
        }
    }

    /// <summary>自检用：列出模式右键菜单的全部文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<string> ContainerMenuHeadersForTest(ContainerInfo container, IDbSession session)
    {
        var menu = BuildContainerMenu(container, session);
        var headers = new List<string>();
        CollectHeaders(menu.Items);
        return headers;

        void CollectHeaders(System.Collections.IEnumerable menuItems)
        {
            foreach (var entry in menuItems)
            {
                if (entry is MenuItem item)
                {
                    headers.Add(item.Header?.ToString() ?? string.Empty);
                    CollectHeaders(item.Items);
                }
            }
        }
    }

    /// <summary>自检用：列出数据库节点右键菜单的全部文案，核对“修改授权”入口挂出。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<string> DatabaseMenuHeadersForTest(string database)
    {
        var menu = BuildDatabaseMenu(database);
        var headers = new List<string>();
        CollectHeaders(menu.Items);
        return headers;

        void CollectHeaders(System.Collections.IEnumerable menuItems)
        {
            foreach (var entry in menuItems)
            {
                if (entry is MenuItem item)
                {
                    headers.Add(item.Header?.ToString() ?? string.Empty);
                    CollectHeaders(item.Items);
                }
            }
        }
    }

    /// <summary>自检用：列出已保存连接右键菜单的全部文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<string> SavedMenuHeadersForTest(SavedConnection saved)
    {
        var menu = BuildSavedMenu(saved);
        var headers = new List<string>();
        CollectHeaders(menu.Items);
        return headers;

        void CollectHeaders(System.Collections.IEnumerable menuItems)
        {
            foreach (var entry in menuItems)
            {
                if (entry is MenuItem item)
                {
                    headers.Add(item.Header?.ToString() ?? string.Empty);
                    CollectHeaders(item.Items);
                }
            }
        }
    }

    /// <summary>PARITY 取证：选中第一棵可用节点，回读选中态底色、左侧高亮条、逐级箭头/图标/文本可视坐标与行高。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string ParityTreeStateForTest()
    {
        var rootItems = _view.Items.OfType<TreeViewItem>().ToArray();
        var selected = _view.SelectedItem as TreeViewItem ?? rootItems.FirstOrDefault();
        if (selected is null)
        {
            return "TREE items=0";
        }

        _view.SelectedItem = selected;
        var selectionBar = selected.Resources.TryGetValue(SchemaTree.SelectionBarKey, out var barValue)
            ? barValue as Border
            : null;
        var barBorders = selected.GetVisualDescendants()
            .OfType<Border>()
            .Count(static border => border.Width is >= 2 and <= 4);
        var barRects = selected.GetVisualDescendants()
            .OfType<Avalonia.Controls.Shapes.Rectangle>()
            .Count(static rect => rect.Width is >= 2 and <= 4);

        var background = BrushHex(selected.Background);
        var minHeight = selected.MinHeight;
        var label = selected.Header is Control headerControl
            ? headerControl.GetType().Name
            : selected.Header?.ToString() ?? string.Empty;

        var rows = MeasureVisibleRows();
        var selectedRow = rows.FirstOrDefault(row => ReferenceEquals(row.Item, selected));
        var selectedArrowX = selectedRow?.ArrowX ?? double.NaN;

        return string.Join(
            "\n",
            [
                $"rootItems={rootItems.Length}",
                $"selected=[{label}]",
                $"selectedBackground={background}",
                $"highlightBars={barBorders + barRects}",
                $"highlightTagged={(selectionBar is null ? 0 : 1)}",
                $"highlightBarWidth={(selectionBar is null ? 0 : selectionBar.Width).ToString("F1", CultureInfo.InvariantCulture)}",
                $"highlightBarAlign={(selectionBar?.HorizontalAlignment.ToString() ?? "none")}",
                $"paddingLeft={FormatX(selectedArrowX)}",
                $"minHeight={(double.IsNaN(minHeight) ? "inherit" : minHeight.ToString("F1", CultureInfo.InvariantCulture))}",
                $"levelArrowX={FormatSeries(rows, static row => row.ArrowX)}",
                $"levelIconX={FormatSeries(rows, static row => row.IconX)}",
                $"levelTextX={FormatSeries(rows, static row => row.TextX)}",
                $"levelArrowIconGap={FormatSeries(rows, static row => row.IconX - row.ArrowX)}",
            ]);
    }

    /// <summary>逐级回读到的可视坐标：行节点、箭头/图标/文本相对树根的 x。</summary>
    private sealed record RowGeometry(TreeViewItem Item, double ArrowX, double IconX, double TextX);

    private List<RowGeometry> MeasureVisibleRows()
    {
        var root = TopLevel.GetTopLevel(_view);
        var rows = new List<RowGeometry>();
        foreach (var rootItem in _view.Items.OfType<TreeViewItem>())
        {
            CollectRowGeometry(rootItem, root, rows);
        }

        return rows;
    }

    private static void CollectRowGeometry(TreeViewItem item, Visual? root, List<RowGeometry> rows)
    {
        var arrow = item.GetVisualDescendants()
            .OfType<ToggleButton>()
            .FirstOrDefault(static button => button.Name == "PART_ExpandCollapseChevron");
        var header = item.Header as Panel;
        var icon = header?.Children.FirstOrDefault(static control => control is not TextBlock) as Control;
        var text = header?.Children.OfType<TextBlock>()
            .FirstOrDefault(static block => block.Tag as string == "tree-label");

        var arrowX = VisualX(arrow, root);
        if (!double.IsNaN(arrowX))
        {
            rows.Add(new RowGeometry(item, arrowX, VisualX(icon, root), VisualX(text, root)));
        }

        foreach (var child in item.Items.OfType<TreeViewItem>())
        {
            CollectRowGeometry(child, root, rows);
        }
    }

    private static double VisualX(Control? control, Visual? root)
    {
        if (control is null || root is null)
        {
            return double.NaN;
        }

        return control.TranslatePoint(new Point(0, 0), root)?.X ?? double.NaN;
    }

    private static string FormatSeries(IEnumerable<RowGeometry> rows, Func<RowGeometry, double> selector)
    {
        var grouped = rows
            .GroupBy(static row => row.Item.Level)
            .OrderBy(static group => group.Key);
        return string.Join(",", grouped.Select(group =>
            $"{group.Key}:{FormatX(selector(group.First()))}"));
    }

    private static string FormatX(double x) =>
        double.IsNaN(x) ? "na" : x.ToString("F1", CultureInfo.InvariantCulture);

    private static string BrushHex(IBrush? brush) =>
        brush is SolidColorBrush solid
            ? $"#{solid.Color.R:X2}{solid.Color.G:X2}{solid.Color.B:X2}"
            : "none";

}
