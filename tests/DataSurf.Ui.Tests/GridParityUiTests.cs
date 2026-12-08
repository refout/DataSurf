using DataSurf.Core.Results.GridParity;
using DataSurf.Desktop.Grid.View;

namespace DataSurf.Ui.Tests;

/// <summary>网格对齐 DataGrip 2026.3：表头菜单规格、筛选浮层文案、胶囊与状态栏 SUM 格式的 headless 断言。</summary>
public sealed class GridParityUiTests
{
    private static readonly string[] ExpectedTopLevelHeaders =
    [
        "复制列名称", "选择列", "固定列", "将此列及之前的列固定", "隐藏列", "隐藏其他列",
        "管理列…", "使列适应窗口", "重置列宽", "ORDER BY", "添加到 ORDER BY",
        "设置本地筛选器", "清除排序", "设置高亮显示语言…", "更改显示类型",
    ];

    [Fact]
    public void 表头菜单十五个顶层行顺序与实拍一致()
    {
        var items = ResultGridView.HeaderMenuSpec;

        Assert.Equal(15, items.Count);
        Assert.Equal(ExpectedTopLevelHeaders, items.Select(static item => item.Header).ToArray());
    }

    [Fact]
    public void 表头菜单置灰项必须写明原因启用项不挂原因()
    {
        foreach (var item in ColumnHeaderMenuItem.AllLeaves)
        {
            if (item.RequiresActiveOrder)
            {
                // 清除排序按实时排序状态裁决：无排序置灰并带原因，有排序可点。
                Assert.False(string.IsNullOrWhiteSpace(item.DisableReason));
                continue;
            }

            if (item.Enabled)
            {
                Assert.Null(item.DisableReason);
            }
            else
            {
                Assert.False(string.IsNullOrWhiteSpace(item.DisableReason));
            }
        }
    }

    [Fact]
    public void 筛选浮层宽度标题表头提示与匹配数对齐()
    {
        Assert.Equal(210.0, FilterPopupSpec.Width, 6);
        Assert.Equal("amount 的本地筛选器", FilterPopupSpec.Title("amount"));
        Assert.Equal("值", FilterPopupSpec.ValueHeader);
        Assert.Equal("计数", FilterPopupSpec.CountHeader);
        Assert.Equal("选择一个复选框来筛选行", FilterPopupSpec.SelectHint);
        Assert.Equal("匹配数 6", FilterPopupSpec.Matched(6));
    }

    [Theory]
    [InlineData("amount", false, "amount")]
    [InlineData("amount", true, "amount DESC")]
    public void ORDERBY标签按方向渲染(string column, bool desc, string expected)
    {
        Assert.Equal(expected, OrderByLabel.Render(column, desc));
    }

    [Fact]
    public void 胶囊与状态栏SUM文本格式对齐()
    {
        Assert.Equal("3 行 ⋮", GridStatusText.Pill(3));
        Assert.Equal("SUM: 115.25  6 个单元  3 行", GridStatusText.Sum("115.25", 6, 3));
    }

    [Fact]
    public void ORDERBY条前缀与清除图标对齐()
    {
        Assert.Equal("ORDER BY ", OrderBarSpec.Prefix);
        Assert.Equal("✕", OrderBarSpec.ClearGlyph);
        Assert.Equal("ORDER BY amount, amount DESC", OrderBarSpec.Prefix + OrderByLabel.Render("amount", false) + ", " + OrderByLabel.Render("amount", true));
    }

    [Fact]
    public void 列选中class名与配色透明度对齐()
    {
        Assert.Equal("column-selected", ColumnSelectionSpec.Class);
        Assert.Equal("#A6D2FF", ColumnSelectionSpec.LightFill);
        Assert.Equal("#214283", ColumnSelectionSpec.DarkFill);
        Assert.Equal(0.4, ColumnSelectionSpec.Opacity, 6);
    }

    [Fact]
    public void 筛选翻页后摘要与胶囊随行数重算()
    {
        Assert.Equal("SUM: 0  4 个单元  4 行", GridStatusText.Sum(null, 4, 4));
        Assert.Equal("SUM: 88.4  10 个单元  5 行", GridStatusText.Sum("88.4", 10, 5));
        Assert.Equal("5 行 ⋮", GridStatusText.Pill(5));
    }
}
