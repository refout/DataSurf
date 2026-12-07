namespace DataSurf.Core.Schema.Model;

/// <summary>一条数据源级 schema 搜索路径条目；开关关闭后该 schema 不参与补全与解析。</summary>
public sealed record ScopePathEntry(string Schema, bool Enabled);

/// <summary>
/// SQL 解析作用域模型：当前文件作用域开关 + 数据源级 schema 搜索路径清单。
/// 界面改动落到这个模型，补全 / 解析按 <see cref="IsSchemaEnabled"/> 过滤候选；
/// 模型本身不碰会话与控件，可在测试里直接回读。
/// </summary>
public sealed class ResolutionScope
{
    /// <summary>是否把当前文件里出现过的对象纳入补全 / 解析作用域。</summary>
    public bool UseFileScope { get; set; } = true;

    private readonly List<ScopePathEntry> _paths = new();

    /// <summary>当前搜索路径条目（只读视图）。</summary>
    public IReadOnlyList<ScopePathEntry> Paths => _paths;

    /// <summary>用会话可见的 schema 清单重建路径条目；已有开关状态按名保留。</summary>
    public void SetSchemas(IEnumerable<string> schemas)
    {
        var kept = _paths.ToDictionary(static entry => entry.Schema, StringComparer.OrdinalIgnoreCase);
        _paths.Clear();
        foreach (var schema in schemas.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(static name => name, StringComparer.Ordinal))
        {
            var enabled = kept.TryGetValue(schema, out var previous) ? previous.Enabled : true;
            _paths.Add(new ScopePathEntry(schema, enabled));
        }
    }

    /// <summary>切换某条 schema 路径的开关；未登记时按开启追加。</summary>
    public void Toggle(string schema)
    {
        var existing = _paths.FirstOrDefault(entry =>
            string.Equals(entry.Schema, schema, StringComparison.OrdinalIgnoreCase));
        if (existing is null)
        {
            _paths.Add(new ScopePathEntry(schema, false));
            return;
        }

        _paths.Remove(existing);
        _paths.Add(existing with { Enabled = !existing.Enabled });
    }

    /// <summary>该 schema 是否参与补全 / 解析；未登记的默认参与。</summary>
    public bool IsSchemaEnabled(string schema)
    {
        var entry = _paths.FirstOrDefault(item =>
            string.Equals(item.Schema, schema, StringComparison.OrdinalIgnoreCase));
        return entry is null || entry.Enabled;
    }

    /// <summary>按启用路径过滤表清单：关闭的 schema 整组移出补全候选。</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> FilterTables(
        IReadOnlyDictionary<string, IReadOnlyList<string>> tables)
    {
        if (_paths.Count == 0)
        {
            return tables;
        }

        return tables
            .Where(pair => IsSchemaEnabled(pair.Key))
            .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.OrdinalIgnoreCase);
    }
}
