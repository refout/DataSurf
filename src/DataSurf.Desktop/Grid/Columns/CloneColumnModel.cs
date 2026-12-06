namespace DataSurf.Desktop.Grid.Columns;

/// <summary>
/// 克隆列的纯数据快照：记录来源列下标与列名，值在克隆时点定格，后续不随原列联动。
/// 不持有控件，方便在无界面测试里直接构造断言。
/// </summary>
internal sealed record CloneColumnModel(int SourceIndex, string SourceName, string DisplayName, object?[] Values)
{
    /// <summary>按源列下标从结果行里定格一份副本；越界行取 null。</summary>
    public static CloneColumnModel Snapshot(int sourceIndex, string sourceName, IReadOnlyList<object?[]> rows)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sourceIndex);
        var values = new object?[rows.Count];
        for (var row = 0; row < rows.Count; row++)
        {
            values[row] = sourceIndex < rows[row].Length ? rows[row][sourceIndex] : null;
        }

        return new CloneColumnModel(sourceIndex, sourceName, sourceName + " 副本", values);
    }
}
