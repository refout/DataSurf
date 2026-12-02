namespace DataSurf.Grid;

public readonly record struct GridColumn(string Name, string TypeName, double Width = 140);

/// <summary>
/// 虚拟化的取行区间计算。与控件无关，纯算术，便于单测与复用。
/// </summary>
public static class GridViewport
{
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
