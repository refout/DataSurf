using DataSurf.Abstractions;

namespace DataSurf.Core.Diagram;

/// <summary>图上一张表：位置与尺寸已算好，界面只负责画。</summary>
public sealed record ErTable(
    string Schema,
    string Name,
    IReadOnlyList<ColumnInfo> Columns,
    IReadOnlyList<ForeignKeyInfo> ForeignKeys,
    double X,
    double Y,
    double Width,
    double Height);

/// <summary>一条外键边：两侧都按表名 + 列名定位，界面自己算锚点。</summary>
public sealed record ErEdge(string FromTable, string FromColumn, string ToTable, string ToColumn);

/// <summary>一张 ER 图：表、边与画布尺寸。</summary>
public sealed record ErDiagram(IReadOnlyList<ErTable> Tables, IReadOnlyList<ErEdge> Edges, double Width, double Height);

/// <summary>
/// ER 布局：按网格排表，每张表高度由可见列数决定；外键指向的表不在范围内就不画边。
/// 不做力导向，位置稳定比“好看”重要。
/// </summary>
public static class ErLayout
{
    /// <summary>每张表框的固定宽度（像素）。</summary>
    public const double TableWidth = 240;

    /// <summary>表标题栏高度（像素）。</summary>
    public const double HeaderHeight = 32;

    /// <summary>单列行高（像素）。</summary>
    public const double RowHeight = 20;

    /// <summary>同一行两张表之间的水平间距（像素）。</summary>
    public const double GapX = 96;

    /// <summary>相邻两行表之间的垂直间距（像素）。</summary>
    public const double GapY = 56;

    /// <summary>画布四周留白（像素）。</summary>
    public const double Margin = 24;

    /// <summary>每张表最多画出的列数，超出部分折叠为一行省略提示。</summary>
    public const int MaxVisibleColumns = 14;

    /// <summary>
    /// 把输入表按方形网格排成 ER 图，计算各表位置与画布尺寸；指向范围外表的外键不生成边。
    /// </summary>
    /// <param name="tables">参与布局的表元数据。</param>
    /// <param name="showColumns">是否在表框内列出列；为 false 时表框只保留标题栏高度。</param>
    /// <returns>位置尺寸算好的 ER 图。</returns>
    public static ErDiagram Build(IReadOnlyList<TableSource> tables, bool showColumns)
    {
        var diagrams = new List<ErTable>(tables.Count);
        var byKey = new Dictionary<string, ErTable>(StringComparer.Ordinal);
        var perRow = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(Math.Max(tables.Count, 1))));
        var x = Margin;
        var y = Margin;
        var rowHeight = 0d;

        for (var i = 0; i < tables.Count; i++)
        {
            var source = tables[i];
            var rows = showColumns ? Math.Min(source.Columns.Count, MaxVisibleColumns) : 0;
            var tableHeight = HeaderHeight + rows * RowHeight + (source.Columns.Count > MaxVisibleColumns ? RowHeight : 0);
            if (i > 0 && i % perRow == 0)
            {
                x = Margin;
                y += rowHeight + GapY;
                rowHeight = 0;
            }

            var table = new ErTable(
                source.Schema,
                source.Name,
                source.Columns,
                source.ForeignKeys,
                x,
                y,
                TableWidth,
                tableHeight);
            diagrams.Add(table);
            byKey[Key(source.Schema, source.Name)] = table;

            x += TableWidth + GapX;
            rowHeight = Math.Max(rowHeight, tableHeight);
        }

        var edges = new List<ErEdge>();
        foreach (var table in diagrams)
        {
            foreach (var key in table.ForeignKeys)
            {
                if (!byKey.ContainsKey(Key(key.RefContainer, key.RefTable)))
                {
                    continue;
                }

                edges.Add(new ErEdge(table.Name, key.Column, key.RefTable, key.RefColumn));
            }
        }

        var width = diagrams.Count == 0
            ? TableWidth + Margin * 2
            : diagrams.Max(static t => t.X + t.Width) + Margin;
        var height = diagrams.Count == 0
            ? HeaderHeight + Margin * 2
            : diagrams.Max(static t => t.Y + t.Height) + Margin;

        return new ErDiagram(diagrams, edges, width, height);
    }

    private static string Key(string schema, string name) =>
        (string.IsNullOrEmpty(schema) ? string.Empty : schema + ".") + name;

    /// <summary>布局输入：一张表的元数据，来自 provider。</summary>
    public sealed record TableSource(
        string Schema,
        string Name,
        IReadOnlyList<ColumnInfo> Columns,
        IReadOnlyList<ForeignKeyInfo> ForeignKeys);
}
