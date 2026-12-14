using Avalonia;
using Avalonia.Controls;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Core.Results.GridParity;
using DataSurf.Core.Values;
using DataSurf.Desktop.Grid.View;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// D27 无头回归：列头「更改显示类型」子菜单按形状出项，切换后单元格文本真实变化；
/// 本地筛选器等于 / 包含变体切换后行数随之变化，复用既有取值与列条件筛选链。
/// </summary>
public sealed class ResultGridViewDisplayTypeFilterHeadlessTests
{
    private static readonly Guid SampleGuid = Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e");

    private static QueryResult SampleResult() => new(
        new[]
        {
            new ColumnInfo("id", "bigint", false, 0, IsPrimaryKey: true),
            new ColumnInfo("payload", "bytea", true, 1),
            new ColumnInfo("uid", "uuid", true, 2),
            new ColumnInfo("name", "text", true, 3),
        },
        new List<object?[]>
        {
            new object?[] { 1L, new byte[] { 1, 2, 3, 4 }, SampleGuid, "apple" },
            new object?[] { 2L, new byte[] { 255, 255 }, SampleGuid, "apricot" },
            new object?[] { 3L, new byte[] { 9, 9, 9 }, SampleGuid, "banana" },
        },
        3,
        TimeSpan.Zero,
        null);

    private static ResultGridView HostInWindow(Window window)
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }

        var grid = new ResultGridView();
        window.Content = grid;
        window.Show();
        window.Measure(new Size(800, 400));
        window.Arrange(new Rect(0, 0, 800, 400));
        Dispatcher.UIThread.RunJobs();
        return grid;
    }

    [Fact]
    public void 更改显示类型子菜单在规格中存在且带子菜单标记()
    {
        var leaf = ColumnHeaderMenuItem.AllLeaves.First(static item => item.Key == "ChangeDisplayType");
        Assert.True(leaf.HasSubmenu);
        Assert.True(leaf.Enabled);
    }

    [Fact]
    public void 目录按形状给出适用显示类型且文案非空()
    {
        Assert.Equal(6, DisplayTypeCatalog.Applicable(ValueShape.Binary).Count);
        Assert.Equal(3, DisplayTypeCatalog.Applicable(ValueShape.Uuid).Count);
        Assert.Equal(4, DisplayTypeCatalog.Applicable(ValueShape.Integer).Count);
        Assert.Equal(new[] { ColumnDisplayType.Auto }, DisplayTypeCatalog.Applicable(ValueShape.Text));

        var binaryMenu = DisplayTypeCatalog.Menu(ValueShape.Binary);
        Assert.Equal(7, binaryMenu.Count);
        Assert.Null(binaryMenu[1]);

        foreach (var type in Enum.GetValues<ColumnDisplayType>())
        {
            var header = DataSurf.Core.Localization.LocalizationService.Instance.Get(DisplayTypeCatalog.HeaderKey(type));
            Assert.False(string.IsNullOrWhiteSpace(header));
        }
    }

    [Fact]
    public async Task 切换二进制显示类型后单元格文本在十六进制与十六进制和ASCII间真实变化()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult());

                var hex = grid.RenderedTextAt(0, 1);
                grid.SetColumnDisplayType(1, ColumnDisplayType.BinaryHexAscii);
                var hexAscii = grid.RenderedTextAt(0, 1);
                grid.SetColumnDisplayType(1, ColumnDisplayType.Auto);
                var restored = grid.RenderedTextAt(0, 1);

                return new { hex, hexAscii, restored };
            },
            CancellationToken.None);

        Assert.Equal("0x01020304", report.hex);
        Assert.Equal("01020304  ....", report.hexAscii);
        Assert.Equal(report.hex, report.restored);
    }

    [Fact]
    public async Task 切换UUID显示类型后标准与互换字节序文本互不相等()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult());

                var standard = grid.RenderedTextAt(0, 2);
                grid.SetColumnDisplayType(2, ColumnDisplayType.BinaryUuidSwapped);
                var swapped = grid.RenderedTextAt(0, 2);
                grid.SetColumnDisplayType(2, ColumnDisplayType.Auto);
                var restored = grid.RenderedTextAt(0, 2);

                return new { standard, swapped, restored };
            },
            CancellationToken.None);

        Assert.Contains('-', report.standard);
        Assert.Contains('-', report.swapped);
        Assert.NotEqual(report.standard, report.swapped);
        Assert.Equal(report.standard, report.restored);
    }

    [Fact]
    public async Task 整数列按时间戳秒渲染出日期时间文本()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult());

                var number = grid.RenderedTextAt(0, 0);
                grid.SetColumnDisplayType(0, ColumnDisplayType.TimestampSeconds);
                var stamp = grid.RenderedTextAt(0, 0);

                return new { number, stamp };
            },
            CancellationToken.None);

        Assert.Equal("1", report.number);
        Assert.NotEqual(report.number, report.stamp);
        Assert.Contains('-', report.stamp);
    }

    [Fact]
    public async Task 本地筛选等于与包含变体切换后行数随之变化()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult());

                var all = grid.VisibleRowCount;

                // 等于：只保留取值精确匹配的一行。
                grid.SetValueFilter(3, new[] { "apple" });
                var equalsRows = grid.VisibleRowCount;

                // 清空取值筛选后切到包含：子串 "ap" 命中 apple 与 apricot 两行。
                grid.SetValueFilter(3, null);
                grid.SetFilterMode(3, ColumnFilterMode.Contains);
                grid.SetColumnCondition(3, "ap");
                var containsRows = grid.VisibleRowCount;

                return new { all, equalsRows, containsRows, mode = grid.FilterModeAt(3) };
            },
            CancellationToken.None);

        Assert.Equal(3, report.all);
        Assert.Equal(1, report.equalsRows);
        Assert.Equal(2, report.containsRows);
        Assert.Equal(ColumnFilterMode.Contains, report.mode);
    }
}
