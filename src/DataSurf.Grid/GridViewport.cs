namespace DataSurf.Grid;

/// <summary>一列的展示元信息：列名、类型名与建议宽度。</summary>
/// <param name="Name">列名。</param>
/// <param name="TypeName">列的数据类型名。</param>
/// <param name="Width">建议列宽（像素），默认 140。</param>
public readonly record struct GridColumn(string Name, string TypeName, double Width = 140);

/// <summary>
/// 虚拟化的取行区间计算。与控件无关，纯算术，便于单测与复用。
/// </summary>
public static class GridViewport
{
    /// <summary>根据可见视口尺寸、行高与纵向偏移，计算需要取行的首末行下标。</summary>
    /// <param name="totalRows">总行数。</param>
    /// <param name="viewportHeight">视口高度。</param>
    /// <param name="rowHeight">单行高度。</param>
    /// <param name="verticalOffset">当前纵向偏移。</param>
    /// <returns>首行下标与末行下标；无可见行时末行为 -1。</returns>
    public static (int First, int Last) Compute(
        int totalRows,
        double viewportHeight,
        double rowHeight,
        double verticalOffset)
    {
        if (totalRows <= 0 || rowHeight <= 0 || viewportHeight <= 0)
        {
            return (0, -1);
        }

        var first = (int)Math.Floor(verticalOffset / rowHeight);
        first = Math.Clamp(first, 0, totalRows - 1);

        var visible = (int)Math.Ceiling(viewportHeight / rowHeight) + 1;
        var last = Math.Min(first + visible, totalRows - 1);
        return (first, last);
    }
}
