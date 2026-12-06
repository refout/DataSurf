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
/// ER 布局：按网格排表，每张表高度由可见列数决定；外键指向的表不在本次范围内就不画边。
/// 不做力导向，位置稳定比“好看”重要。
/// </summary>
public static class ErLayout
{
    public const double TableWidth = 240;
    public const double HeaderHeight = 32;
    public const double RowHeight = 20;
    public const double GapX = 96;
    public const double GapY = 56;
    public const double Margin = 24;
    public const int MaxVisibleColumns = 14;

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
