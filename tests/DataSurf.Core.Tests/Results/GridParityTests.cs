using DataSurf.Core.Results;
using DataSurf.Core.Results.GridParity;

namespace DataSurf.Core.Tests.Results;

/// <summary>DataGrip 2026.3 网格列头 / 筛选浮层 / 状态栏口径的纯规则回归。</summary>
[Collection(GlobalLocalizationStateCollection.Name)]
public sealed class GridParityTests
{
    private static readonly string[] ExpectedTopLevelHeaders =
    [
        "复制列名称", "选择列", "固定列", "将此列及之前的列固定", "隐藏列", "隐藏其他列",
        "管理列…", "使列适应窗口", "重置列宽", "ORDER BY", "添加到 ORDER BY",
        "设置本地筛选器", "清除排序", "设置高亮显示语言…", "更改显示类型",
    ];

    [Fact]
    public void 列头菜单十五个顶层行且顺序与实拍一致()
    {
        var items = ColumnHeaderMenuItem.Items;

        Assert.Equal(15, items.Count);
        Assert.Equal(ExpectedTopLevelHeaders, items.Select(static item => item.Header).ToArray());
    }

    [Fact]
    public void 菜单项键唯一且禁用项必须带原因()
    {
        var all = ColumnHeaderMenuItem.Items
            .SelectMany(static item => item.IsGroupHeader ? item.Children.Prepend(item) : new[] { item })
            .ToArray();

        Assert.Equal(all.Select(static item => item.Key).Distinct().Count(), all.Length);
        foreach (var item in ColumnHeaderMenuItem.AllLeaves)
        {
            if (item.RequiresActiveOrder)
            {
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

    private static readonly string[] DeprecatedActionKeys =
    [
        "ResetColumnWidth",
        "ClearSort",
        "AddToSort",
        "AddToOrderByAscending",
        "AddToOrderByDescending",
        "FitColumnWidth",
        "FitColumnWidthToViewport",
        "HighlightLanguage",
        "LocalFilter",
    ];

    private static readonly string[] RealActionKeys =
    [
        "action.ResetColumnsWidth",
        "action.Console.TableResult.ColumnSortReset",
        "action.Console.TableResult.ColumnSortAddAsc",
        "action.Console.TableResult.ColumnSortAddDesc",
        "action.FitColumnWidthToViewport",
        "action.Console.TableResult.ChangeColumnLanguage",
        "action.Console.TableResult.ColumnLocalFilter",
    ];

    [Fact]
    public void 菜单项键使用官方实名旧推测键与未证实透视项不再出现()
    {
        var allKeys = ColumnHeaderMenuItem.Items
            .SelectMany(static item => item.IsGroupHeader ? item.Children.Prepend(item) : new[] { item })
            .Select(static item => item.Key)
            .ToArray();

        foreach (var deprecated in DeprecatedActionKeys)
        {
            Assert.DoesNotContain(deprecated, allKeys);
        }

        foreach (var real in RealActionKeys)
        {
            Assert.Contains(real, allKeys);
        }

        Assert.DoesNotContain("PivotValues", allKeys);
    }

    [Fact]
    public void 单击列头只选列不触发排序()
    {
        var intent = HeaderGesture.Interpret(doubleClick: false, new HeaderModifiers(false, false, false));

        Assert.Equal(HeaderGestureIntent.SelectColumn, intent);
    }

    [Fact]
    public void Alt单击追加升序Alt双击追加降序()
    {
        var alt = new HeaderModifiers(true, false, false);

        Assert.Equal(HeaderGestureIntent.AppendAscending, HeaderGesture.Interpret(false, alt));
        Assert.Equal(HeaderGestureIntent.AppendDescending, HeaderGesture.Interpret(true, alt));
    }

    [Fact]
    public void 配置Ctrl修饰键后Ctrl点击追加Alt点击只选列()
    {
        var previous = HeaderGesture.AppendModifier;
        try
        {
            HeaderGesture.AppendModifier = "ctrl";
            var control = new HeaderModifiers(false, false, true);
            var alt = new HeaderModifiers(true, false, false);

            Assert.Equal(HeaderGestureIntent.AppendAscending, HeaderGesture.Interpret(false, control));
            Assert.Equal(HeaderGestureIntent.SelectColumn, HeaderGesture.Interpret(false, alt));
        }
        finally
        {
            HeaderGesture.AppendModifier = previous;
        }
    }

    [Fact]
    public void 显式修饰键重载按Shift追加()
    {
        var shift = new HeaderModifiers(false, true, false);
        var alt = new HeaderModifiers(true, false, false);

        Assert.Equal(HeaderGestureIntent.AppendAscending, HeaderGesture.Interpret(false, shift, "shift"));
        Assert.Equal(HeaderGestureIntent.SelectColumn, HeaderGesture.Interpret(false, alt, "shift"));
    }

    [Theory]
    [InlineData("Backspace", true)]
    [InlineData("Delete", false)]
    public void CtrlAltShiftBackspace清除排序(string key, bool expected)
    {
        var combo = new HeaderModifiers(Alt: true, Shift: true, Control: true);

        Assert.Equal(expected, HeaderGesture.IsClearSort(combo, key));
    }

    [Fact]
    public void 筛选浮层文案表头宽度对齐实拍()
    {
        Assert.Equal("amount 的本地筛选器", FilterPopupSpec.Title("amount"));
        Assert.Equal("值", FilterPopupSpec.ValueHeader);
        Assert.Equal("计数", FilterPopupSpec.CountHeader);
        Assert.Equal("选择一个复选框来筛选行", FilterPopupSpec.SelectHint);
        Assert.Equal("匹配数 6", FilterPopupSpec.Matched(6));
        Assert.Equal(210.0, FilterPopupSpec.Width, 6);
    }

    [Theory]
    [InlineData("amount", false, "amount")]
    [InlineData("amount", true, "amount DESC")]
    public void ORDERBY标签按方向渲染(string column, bool desc, string expected)
    {
        Assert.Equal(expected, OrderByLabel.Render(column, desc));
    }

    [Fact]
    public void 状态栏胶囊与SUM文本格式对齐()
    {
        Assert.Equal("3 行", GridStatusText.Pill(3));
        Assert.Equal("SUM: 115.25  6 个单元  3 行", GridStatusText.Sum("115.25", 6, 3));
    }

    [Fact]
    public void 选中行底色与主文字对比度达到AA()
    {
        var light = Rgb(ParityColors.LightSelected);
        var dark = Rgb(ParityColors.DarkSelected);
        var lightBody = Rgb("#24292F");
        var darkBody = Rgb("#BCBEC4");

        var lightRatio = Contrast.Ratio(lightBody.R, lightBody.G, lightBody.B, light.R, light.G, light.B);
        var darkRatio = Contrast.Ratio(darkBody.R, darkBody.G, darkBody.B, dark.R, dark.G, dark.B);

        Assert.True(lightRatio >= 4.5, "浅色选中行对比度 " + lightRatio.ToString("0.00"));
        Assert.True(darkRatio >= 4.5, "深色选中行对比度 " + darkRatio.ToString("0.00"));
    }

    private static (int R, int G, int B) Rgb(string hex)
    {
        var h = hex.TrimStart('#');
        return (Convert.ToInt32(h[..2], 16), Convert.ToInt32(h[2..4], 16), Convert.ToInt32(h[4..6], 16));
    }
}
