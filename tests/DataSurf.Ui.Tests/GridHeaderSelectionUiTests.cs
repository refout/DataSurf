using DataSurf.Core.Results.GridParity;
using DataSurf.Desktop.Grid.View;

namespace DataSurf.Ui.Tests;

/// <summary>
/// 列头右键菜单规格接线、列级高亮 class 切换与 ORDER BY 条状态的 headless 回归。
/// 控件实例在 headless 下不可构造，这里经桌面内部静态规格与 class 归属模型回放规则：
/// 菜单顺序 / 置灰原因、选中列切换不残留旧列 class、条文本按追加次序拼接。
/// </summary>
public sealed class GridHeaderSelectionUiTests
{
    private static readonly string[] ExpectedTopLevelHeaders =
    [
        "复制列名称", "选择列", "固定列", "将此列及之前的列固定", "隐藏列", "隐藏其他列",
        "管理列…", "使列适应窗口", "重置列宽", "ORDER BY", "添加到 ORDER BY",
        "设置本地筛选器", "清除排序", "设置高亮显示语言…", "更改显示类型",
    ];

    [Fact]
    public void 桌面表头菜单规格与DataGrip顺序一致()
    {
        var items = ResultGridView.HeaderMenuSpec;

        Assert.Equal(15, items.Count);
        Assert.Equal(ExpectedTopLevelHeaders, items.Select(static item => item.Header).ToArray());
    }

    [Fact]
    public void 两个分组标题不可点子项次序与文案一致()
    {
        var groups = ResultGridView.HeaderMenuSpec.Where(static item => item.IsGroupHeader).ToArray();

        Assert.Equal(new[] { "OrderByGroup", "AddToOrderByGroup" },
            groups.Select(static item => item.Key).ToArray());
        Assert.Equal(new[] { "升序", "降序" }, groups[0].Children.Select(static item => item.Header).ToArray());
        Assert.Equal(new[] { "升序", "降序" }, groups[1].Children.Select(static item => item.Header).ToArray());

        foreach (var group in groups)
        {
            Assert.False(group.IsEffectiveEnabled(hasActiveOrder: true));
        }
    }

    [Fact]
    public void 表头菜单未落地功能置灰且原因非空()
    {
        var leaves = ColumnHeaderMenuItem.AllLeaves;
        var disabled = leaves.Where(static item => !item.Enabled).ToArray();

        Assert.Equal(
            new[] { "action.Console.TableResult.ChangeColumnLanguage", "ChangeDisplayType" },
            disabled.Select(static item => item.Key).ToArray());
        foreach (var item in disabled)
        {
            Assert.False(string.IsNullOrWhiteSpace(item.DisableReason));
        }

        foreach (var item in leaves.Where(static leaf => !leaf.RequiresActiveOrder && leaf.Enabled))
        {
            Assert.Null(item.DisableReason);
        }
    }

    [Fact]
    public void 无排序时清除排序置灰且原因非空有排序时可点()
    {
        var clearSort = ColumnHeaderMenuItem.AllLeaves.First(static item => item.Key == "action.Console.TableResult.ColumnSortReset");

        Assert.False(clearSort.IsEffectiveEnabled(hasActiveOrder: false));
        Assert.False(string.IsNullOrWhiteSpace(clearSort.DisableReason));
        Assert.True(clearSort.IsEffectiveEnabled(hasActiveOrder: true));
    }

    [Fact]
    public void 列高亮class随选中列切换旧列不残留()
    {
        Assert.Equal("column-selected", ColumnSelectionSpec.Class);
        Assert.Equal(0.4, ColumnSelectionSpec.Opacity, 6);

        var selection = new ColumnHighlightModel(["A", "B"]);

        selection.Select("A");
        Assert.True(selection.HasClass("A"));
        Assert.False(selection.HasClass("B"));

        selection.Select("B");
        Assert.False(selection.HasClass("A"));
        Assert.True(selection.HasClass("B"));
        Assert.Equal(new[] { "B" }, selection.SelectedColumnsWithClass);
    }

    [Fact]
    public void ORDERBY条无排序隐藏按追加次序拼接前缀与清除图标()
    {
        Assert.Equal("ORDER BY ", OrderBarSpec.Prefix);
        Assert.Equal("✕", OrderBarSpec.ClearGlyph);

        Assert.False(HasBar([]));
        Assert.Equal(string.Empty, RenderBar([]));

        var single = new (string Column, bool Descending)[] { ("amount", false) };
        Assert.Equal("ORDER BY amount", OrderBarSpec.Prefix + RenderBar(single));

        var multi = new (string Column, bool Descending)[] { ("amount", false), ("amount", true) };
        Assert.Equal("ORDER BY amount, amount DESC", OrderBarSpec.Prefix + RenderBar(multi));
    }

    private static bool HasBar(IReadOnlyList<(string Column, bool Descending)> orders) => orders.Count > 0;

    private static string RenderBar(IReadOnlyList<(string Column, bool Descending)> orders) =>
        string.Join(", ", orders.Select(order => OrderByLabel.Render(order.Column, order.Descending)));

    /// <summary>回放 <c>ApplyColumnHighlight</c> 的 class 归属：仅当前选中列挂 class，切换即摘除旧列。</summary>
    private sealed class ColumnHighlightModel
    {
        private readonly HashSet<string> _highlighted = [];
        private readonly IReadOnlyList<string> _columns;

        public ColumnHighlightModel(IReadOnlyList<string> columns) => _columns = columns;

        public void Select(string column)
        {
            foreach (var candidate in _columns)
            {
                if (candidate == column)
                {
                    _highlighted.Add(candidate);
                }
                else
                {
                    _highlighted.Remove(candidate);
                }
            }
        }

        public bool HasClass(string column) => _highlighted.Contains(column);

        public IReadOnlyList<string> SelectedColumnsWithClass =>
            _highlighted.OrderBy(static name => name, StringComparer.Ordinal).ToArray();
    }
}
