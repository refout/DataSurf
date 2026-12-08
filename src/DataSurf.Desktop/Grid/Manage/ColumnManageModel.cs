namespace DataSurf.Desktop.Grid.Manage;

/// <summary>列管理面板的一行：结果列元数据、类型小标记与打开面板时的可见性。</summary>
/// <param name="Index">结果列原始下标。</param>
/// <param name="Name">列名；排序条与筛选按这个名字取元数据，不依赖列是否可见。</param>
/// <param name="TypeName">提供者给出的类型名；仅作标记与提示，不参与可见性判断。</param>
/// <param name="Glyph">复用表头类型小标记逻辑产出的单字符标记。</param>
/// <param name="Visible">面板打开时该列是否可见。</param>
internal sealed record ColumnManageEntry(int Index, string Name, string TypeName, string Glyph, bool Visible);

/// <summary>
/// 列管理面板的勾选状态机：不依赖界面控件，便于无头测试回放。
/// 打开面板时对可见性拍快照；「恢复默认」回到这份快照，而不是回到 DataGrip 的默认布局。
/// 搜索过滤只决定条目是否在列表里出现，不改写任何勾选状态。
/// </summary>
internal sealed class ColumnManageModel
{
    private readonly List<ColumnManageEntry> _entries;
    private readonly Dictionary<int, bool> _snapshot;
    private readonly Dictionary<int, bool> _current;

    public ColumnManageModel(IReadOnlyList<ColumnManageEntry> entries)
    {
        _entries = entries.ToList();
        _snapshot = entries.ToDictionary(static entry => entry.Index, static entry => entry.Visible);
        _current = new Dictionary<int, bool>(_snapshot);
    }

    /// <summary>全部结果列（含已隐藏列），顺序与结果集一致。</summary>
    public IReadOnlyList<ColumnManageEntry> Entries => _entries;

    /// <summary>面板打开时的可见性快照；取消与「恢复默认」都回到这份表。</summary>
    public IReadOnlyDictionary<int, bool> Snapshot => _snapshot;

    /// <summary>当前勾选表；实时预览期间随勾选变化。</summary>
    public IReadOnlyDictionary<int, bool> Current => _current;

    /// <summary>某列当前是否勾选；下标认不出按未勾选处理。</summary>
    public bool IsChecked(int index) => _current.TryGetValue(index, out var visible) && visible;

    /// <summary>写入单列勾选；不直接动网格，由对话框把预览落到视图。</summary>
    public void SetChecked(int index, bool visible) => _current[index] = visible;

    /// <summary>批量全选或全不选；只改当前勾选表，过滤中的条目也一并记账。</summary>
    public void CheckAll(bool visible)
    {
        foreach (var index in _current.Keys.ToArray())
        {
            _current[index] = visible;
        }
    }

    /// <summary>把当前勾选表还原为打开面板时的快照。</summary>
    public void RestoreSnapshot()
    {
        foreach (var pair in _snapshot)
        {
            _current[pair.Key] = pair.Value;
        }
    }

    /// <summary>按列名大小写不敏感过滤；空串返回全部。匹配结果不携带勾选变更。</summary>
    public IReadOnlyList<ColumnManageEntry> Filter(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return _entries;
        }

        return _entries
            .Where(entry => entry.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }
}
