using Avalonia.Controls;
using Avalonia.VisualTree;
using FluentIcons.Avalonia.Fluent;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    /// <summary>自检回读：最外层内容容器（顶部条 + 网格覆盖层宿主）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Panel? ResultContentPanelForTest => Content as Panel;

    /// <summary>自检回读：网格覆盖层宿主（网格、空态、聚合浮层、分页条与药丸都挂在这里）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Panel? ResultOverlayHostForTest => _pagingOverlayHost;

    /// <summary>自检回读：聚合浮层控件。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Border? AggregateBarForTest => _aggregateBar;

    /// <summary>自检回读：底层结果网格控件。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Control? ResultGridForTest => _grid;

    /// <summary>自检回读：第四批动作事件是否已被外壳订阅（表数据页接线用）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool Grid4WiredForTest =>
        DumpRequested is not null
        && AddColumnRequested is not null
        && ImportCsvRequested is not null
        && ColumnOptionsRequested is not null;

    /// <summary>PARITY 取证回读：列表头物理高度（DIP）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal double ParityHeaderHeightForTest => _grid.ColumnHeaderHeight;

    /// <summary>PARITY 取证回读：数据行物理高度（DIP）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal double ParityRowHeightForTest => _grid.RowHeight;

    /// <summary>PARITY 取证回读：单元格字号（DIP，已乘缩放系数）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal double ParityCellFontSizeForTest => _grid.FontSize;

    /// <summary>PARITY 取证回读：行号栏物理宽度（DIP）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal double ParityRowHeaderWidthForTest => _grid.RowHeaderWidth;

    /// <summary>PARITY 取证回读：当前可见列数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int ParityColumnCountForTest => _grid.Columns.Count;

    /// <summary>PARITY 取证回读：空态文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string ParityEmptyTextForTest => _empty.Text ?? string.Empty;

    /// <summary>PARITY 取证回读：空态文案对齐方式（水平/垂直）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string ParityEmptyAlignForTest =>
        _empty.HorizontalAlignment + "/" + _empty.VerticalAlignment;

    /// <summary>PARITY 取证回读：空态文案是否可见。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool ParityEmptyVisibleForTest => _empty.IsVisible;

    /// <summary>
    /// 自检回读：指定列头排序指示槽的内容控件（未排序占位 / 方向箭头 / 箭头加级别号面板）；
    /// 列越界或表头未建返回 null。
    /// </summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Control? SortSlotContentForTest(int index) =>
        index >= 0 && index < _headerSortSlots.Count ? _headerSortSlots[index].Content as Control : null;

    /// <summary>自检回读：指定列头类型字形字号（DIP）；列越界或表头未建返回 null。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal double? TypeGlyphFontSizeForTest(int index) =>
        index >= 0 && index < _headerGlyphs.Count ? _headerGlyphs[index].FontSize : null;

    /// <summary>自检回读：指定列头类型字形文本块；列越界或表头未建返回 null。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal TextBlock? HeaderTypeGlyphForTest(int index) =>
        index >= 0 && index < _headerGlyphs.Count ? _headerGlyphs[index] : null;

    /// <summary>自检回读：当前缩放下按字符数估算的列宽（DIP）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal static double DebugEstimateColumnWidthForTest(int chars) => EstimateColumnWidth(chars, 110, 360);

    /// <summary>自检回读：指定列头漏斗 FluentIcon；列越界或表头未建返回 null。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal FluentIcon? HeaderFunnelIconForTest(int index)
    {
        if (index < 0 || index >= _headerFilters.Count)
        {
            return null;
        }

        return new[] { _headerFilters[index].Content }
            .Concat(_headerFilters[index].GetVisualDescendants())
            .OfType<FluentIcon>()
            .FirstOrDefault(icon => icon.Tag as string == "filter-funnel");
    }

    /// <summary>自检回读：指定列头列名文本块；列越界或表头未建返回 null。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal TextBlock? HeaderLabelForTest(int index) =>
        index >= 0 && index < _headerLabels.Count ? _headerLabels[index] : null;

    /// <summary>自检回读：指定列头排序槽内图标的方框宽度（DIP）；无图标返回 null。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal double? HeaderIconBoxWidthForTest(int index)
    {
        var content = SortSlotContentForTest(index);
        if (content is null)
        {
            return null;
        }

        var icons = new[] { content }.Concat(content.GetVisualDescendants()).OfType<FluentIcon>();
        return icons.Max(icon => icon.Width);
    }

    /// <summary>自检回读：把指定列宽压到给定值（DIP），用于最小列宽截断断言。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetColumnWidthForTest(int index, double width)
    {
        if (index >= 0 && index < _grid.Columns.Count)
        {
            _grid.Columns[index].Width = new DataGridLength(width);
        }
    }

}
