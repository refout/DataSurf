using DataSurf.Core.Results.GridParity;

namespace DataSurf.Core.Tests.Results;

/// <summary>
/// 列头手势 → 排序状态机 → ORDER BY 条 / 状态栏摘要文案的离线回归。
/// 手势意图、清除组合、标签渲染与文案常量直接断言产品纯规则；排序序列按产品同形的
/// (Column, Descending) 列表回放 DataGrip 2026.3 口径：裸单击不动排序，Alt 追加，
/// 同列再按翻转方向，清除后集合 / 条文本 / 可见性一并归位。
/// </summary>
[Collection(GlobalLocalizationStateCollection.Name)]
public sealed class GridHeaderOrderRuleTests
{
    private static readonly HeaderModifiers None = new(Alt: false, Shift: false, Control: false);
    private static readonly HeaderModifiers AltOnly = new(Alt: true, Shift: false, Control: false);
    private static readonly HeaderModifiers ClearCombo = new(Alt: true, Shift: true, Control: true);

    private static readonly string[] ExpectedTopLevelHeaders =
    [
        "复制列名称", "选择列", "固定列", "将此列及之前的列固定", "隐藏列", "隐藏其他列",
        "管理列…", "使列适应窗口", "重置列宽", "ORDER BY", "添加到 ORDER BY",
        "设置本地筛选器", "清除排序", "设置高亮显示语言…", "更改显示类型",
    ];

    private static readonly string[] ExpectedOrderByChildren = ["升序", "降序"];
    private static readonly string[] ExpectedAddToOrderByChildren = ["升序", "降序"];

    [Fact]
    public void 裸单击解释为选列且不改动排序集合()
    {
        var intent = HeaderGesture.Interpret(doubleClick: false, None);
        Assert.Equal(HeaderGestureIntent.SelectColumn, intent);

        var orders = new OrderSequence();
        orders.Apply(HeaderGestureIntent.AppendAscending, "amount");
        var before = orders.Orders.ToArray();

        orders.Apply(intent, "amount");

        Assert.Equal(before, orders.Orders.ToArray());
    }

    [Fact]
    public void Alt单击在已有排序上追加升序而不替换既有列()
    {
        Assert.Equal(HeaderGestureIntent.AppendAscending, HeaderGesture.Interpret(false, AltOnly));

        var orders = new OrderSequence();
        orders.Apply(HeaderGestureIntent.AppendAscending, "amount");

        orders.Apply(HeaderGestureIntent.AppendAscending, "id");

        Assert.Equal(new[] { ("amount", false), ("id", false) }, orders.Orders.ToArray());
    }

    [Fact]
    public void 已有同列再次Alt单击翻转到另一方向()
    {
        var orders = new OrderSequence();
        orders.Apply(HeaderGestureIntent.AppendAscending, "amount");

        orders.Apply(HeaderGestureIntent.AppendAscending, "amount");

        Assert.Equal(new[] { ("amount", true) }, orders.Orders.ToArray());
    }

    [Fact]
    public void Alt双击追加降序()
    {
        Assert.Equal(HeaderGestureIntent.AppendDescending, HeaderGesture.Interpret(true, AltOnly));

        var orders = new OrderSequence();
        orders.Apply(HeaderGestureIntent.AppendAscending, "amount");
        orders.Apply(HeaderGestureIntent.AppendDescending, "id");

        Assert.Equal(new[] { ("amount", false), ("id", true) }, orders.Orders.ToArray());
    }

    [Fact]
    public void 双击与两次单击意图可区分()
    {
        // Alt+单击追加升序，Alt+双击追加降序；裸单击 / 裸双击都只选列，不把两次单击识别成双击。
        Assert.Equal(HeaderGestureIntent.AppendAscending, HeaderGesture.Interpret(false, AltOnly));
        Assert.Equal(HeaderGestureIntent.AppendDescending, HeaderGesture.Interpret(true, AltOnly));
        Assert.Equal(HeaderGestureIntent.SelectColumn, HeaderGesture.Interpret(false, None));
        Assert.Equal(HeaderGestureIntent.SelectColumn, HeaderGesture.Interpret(true, None));
    }

    [Fact]
    public void 同列连续两次Alt单击翻转两次回到原方向()
    {
        var orders = new OrderSequence();
        var recorded = new List<bool>();

        orders.Apply(HeaderGestureIntent.AppendAscending, "amount");
        recorded.Add(orders.Orders[0].Descending);

        orders.Apply(HeaderGestureIntent.AppendAscending, "amount");
        recorded.Add(orders.Orders[0].Descending);

        orders.Apply(HeaderGestureIntent.AppendAscending, "amount");
        recorded.Add(orders.Orders[0].Descending);

        Assert.Equal(new[] { false, true, false }, recorded);
        Assert.Equal(new[] { ("amount", false) }, orders.Orders.ToArray());
    }

    [Theory]
    [InlineData("Backspace", true)]
    [InlineData("backspace", true)]
    [InlineData("Delete", false)]
    [InlineData("Enter", false)]
    public void 清除排序只认CtrlAltShiftBackspace(string key, bool expected)
    {
        Assert.Equal(expected, HeaderGesture.IsClearSort(ClearCombo, key));
    }

    [Fact]
    public void 缺少任一修饰键不构成清除组合()
    {
        Assert.False(HeaderGesture.IsClearSort(new HeaderModifiers(Alt: true, Shift: true, Control: false), "Backspace"));
        Assert.False(HeaderGesture.IsClearSort(new HeaderModifiers(Alt: true, Shift: false, Control: true), "Backspace"));
        Assert.False(HeaderGesture.IsClearSort(new HeaderModifiers(Alt: false, Shift: true, Control: true), "Backspace"));
    }

    [Fact]
    public void 清除后排序集合为空条文本为空且不可见()
    {
        var orders = new OrderSequence();
        orders.Apply(HeaderGestureIntent.AppendAscending, "amount");
        orders.Apply(HeaderGestureIntent.AppendDescending, "id");

        orders.Clear();

        Assert.Empty(orders.Orders);
        Assert.Equal(string.Empty, orders.BarText());
        Assert.False(orders.BarVisible);
    }

    [Fact]
    public void ORDERBY条无排序隐藏单列与多列按追加次序渲染()
    {
        var empty = new OrderSequence();
        Assert.False(empty.BarVisible);
        Assert.Equal(string.Empty, empty.BarText());

        var single = new OrderSequence();
        single.Apply(HeaderGestureIntent.AppendAscending, "amount");
        Assert.Equal("ORDER BY amount", OrderBarSpec.Prefix + single.BarText());

        var multi = new (string Column, bool Descending)[] { ("amount", false), ("amount", true) };
        var multiText = OrderBarSpec.Prefix +
            string.Join(", ", multi.Select(order => OrderByLabel.Render(order.Column, order.Descending)));
        Assert.Equal("ORDER BY amount, amount DESC", multiText);
    }

    [Fact]
    public void 状态栏SUM双空格分隔并保留数值精度()
    {
        var summary = GridStatusText.Sum("115.25", 6, 3);

        Assert.Equal("SUM: 115.25  6 个单元  3 行", summary);
        Assert.Equal(new[] { "SUM: 115.25", "6 个单元", "3 行" },
            summary.Split("  ", StringSplitOptions.None));
    }

    [Fact]
    public void 摘要无数值或空行时退回零口径()
    {
        Assert.Equal("SUM: 0  4 个单元  4 行", GridStatusText.Sum(null, 4, 4));
        Assert.Equal("SUM: 0  0 个单元  0 行", GridStatusText.Sum("   ", 0, 0));
    }

    [Fact]
    public void 顶层十五行顺序与实拍一致()
    {
        var items = ColumnHeaderMenuItem.Items;

        Assert.Equal(15, items.Count);
        Assert.Equal(ExpectedTopLevelHeaders, items.Select(static item => item.Header).ToArray());
    }

    [Fact]
    public void 两个分组标题不可点子项次序与文案一致()
    {
        var groups = ColumnHeaderMenuItem.Items.Where(static item => item.IsGroupHeader).ToArray();

        Assert.Equal(new[] { "OrderByGroup", "AddToOrderByGroup" },
            groups.Select(static item => item.Key).ToArray());
        Assert.Equal(ExpectedOrderByChildren, groups[0].Children.Select(static item => item.Header).ToArray());
        Assert.Equal(ExpectedAddToOrderByChildren, groups[1].Children.Select(static item => item.Header).ToArray());

        foreach (var group in groups)
        {
            // 分组标题不是可点项：任何排序状态下都不可点击。
            Assert.False(group.IsEffectiveEnabled(hasActiveOrder: true));
            Assert.NotEmpty(group.Children);
        }
    }

    [Fact]
    public void 静态置灰项写明原因其余叶子不挂原因()
    {
        var leaves = ColumnHeaderMenuItem.AllLeaves;
        var disabled = leaves.Where(static item => !item.Enabled).ToArray();

        Assert.Equal(new[] { "action.Console.TableResult.ChangeColumnLanguage" },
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
    public void 无排序时清除排序置灰且有原因有排序时可点()
    {
        var clearSort = ColumnHeaderMenuItem.AllLeaves.First(static item => item.Key == "action.Console.TableResult.ColumnSortReset");

        Assert.True(clearSort.RequiresActiveOrder);
        Assert.False(clearSort.IsEffectiveEnabled(hasActiveOrder: false));
        Assert.False(string.IsNullOrWhiteSpace(clearSort.DisableReason));
        Assert.True(clearSort.IsEffectiveEnabled(hasActiveOrder: true));
    }

    /// <summary>回放排序序列；形状与产品回库排序列表 (Column, Descending) 一致。</summary>
    private sealed class OrderSequence
    {
        private readonly List<(string Column, bool Descending)> _orders = [];

        public IReadOnlyList<(string Column, bool Descending)> Orders => _orders;

        public void Apply(HeaderGestureIntent intent, string column)
        {
            switch (intent)
            {
                case HeaderGestureIntent.SelectColumn:
                    break;
                case HeaderGestureIntent.AppendAscending:
                    Append(column, descending: false);
                    break;
                case HeaderGestureIntent.AppendDescending:
                    Append(column, descending: true);
                    break;
            }
        }

        public void Clear() => _orders.Clear();

        public string BarText() =>
            string.Join(", ", _orders.Select(order => OrderByLabel.Render(order.Column, order.Descending)));

        public bool BarVisible => _orders.Count > 0;

        private void Append(string column, bool descending)
        {
            var existing = _orders.FindIndex(order =>
                order.Column.Equals(column, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0)
            {
                // 同列再次手势：位置不变，方向翻到另一侧，不追加重复条目。
                _orders[existing] = (column, !_orders[existing].Descending);
            }
            else
            {
                _orders.Add((column, descending));
            }
        }
    }
}
