using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Workspace;

/// <summary>用法结果排序口径：按对象名或按所在文件（限定名）。</summary>
public enum UsageSortMode
{
    /// <summary>组内与组间都按对象名排序。</summary>
    ByObject,

    /// <summary>组间按限定名（schema.object）排序。</summary>
    ByFile,
}

/// <summary>一个用法分组：同一被引用对象下的全部命中。</summary>
internal sealed class UsageGroupView
{
    public UsageGroupView(string kind, string schema, string name, IReadOnlyList<UsageHit> hits, bool expanded)
    {
        Kind = kind;
        Schema = schema;
        Name = name;
        QualifiedName = schema + "." + name;
        Hits = hits;
        Expanded = expanded;
    }

    public string Kind { get; }

    public string Schema { get; }

    public string Name { get; }

    public string QualifiedName { get; }

    public IReadOnlyList<UsageHit> Hits { get; }

    public bool Expanded { get; }

    /// <summary>分组类型的展示标签：表 / 视图 / 例程 / 外键等。</summary>
    public string KindLabel => UsageResultModel.KindLabel(Kind);

    internal UsageGroupView WithExpanded(bool expanded) =>
        new(Kind, Schema, Name, Hits, expanded);
}

/// <summary>
/// 用法结果的纯逻辑模型：分组、折叠、排序与“仅显示当前组”过滤都在这里完成，
/// 不依赖任何 Avalonia 控件，便于单测覆盖。
/// </summary>
internal sealed class UsageResultModel
{
    private readonly IReadOnlyList<UsageHit> _hits;
    private readonly HashSet<string> _collapsed = new(StringComparer.Ordinal);
    private string? _activeGroupName;

    public UsageResultModel(IReadOnlyList<UsageHit> hits)
    {
        _hits = hits ?? Array.Empty<UsageHit>();
        Rebuild();
    }

    public UsageSortMode SortMode { get; private set; } = UsageSortMode.ByObject;

    public bool ShowOnlyActiveGroup { get; private set; }

    public string? ActiveGroupName => _activeGroupName;

    /// <summary>全部命中数（未过滤前）。</summary>
    public int TotalCount => _hits.Count;

    /// <summary>当前可见分组数。</summary>
    public int GroupCount => Groups.Count;

    /// <summary>当前可见命中数。</summary>
    public int VisibleCount => Groups.Sum(static group => group.Hits.Count);

    public IReadOnlyList<UsageGroupView> Groups { get; private set; } = Array.Empty<UsageGroupView>();

    /// <summary>切换排序口径并重建视图。</summary>
    public void CycleSortMode()
    {
        SortMode = SortMode == UsageSortMode.ByObject ? UsageSortMode.ByFile : UsageSortMode.ByObject;
        Rebuild();
    }

    /// <summary>开关“仅显示当前组”；关闭时不清除当前组记录。</summary>
    public void SetShowOnlyActiveGroup(bool value)
    {
        ShowOnlyActiveGroup = value;
        Rebuild();
    }

    /// <summary>把指定分组记为当前组（供“仅显示当前组”过滤使用）。</summary>
    public void ActivateGroup(string? qualifiedName)
    {
        _activeGroupName = string.IsNullOrWhiteSpace(qualifiedName) ? null : qualifiedName;
        Rebuild();
    }

    /// <summary>折叠 / 展开指定分组。</summary>
    public void ToggleExpanded(string qualifiedName)
    {
        if (_collapsed.Contains(qualifiedName))
        {
            _collapsed.Remove(qualifiedName);
        }
        else
        {
            _collapsed.Add(qualifiedName);
        }

        Rebuild();
    }

    public UsageGroupView? FindGroup(string qualifiedName) =>
        Groups.FirstOrDefault(group => group.QualifiedName.Equals(qualifiedName, StringComparison.Ordinal));

    /// <summary>类型类型到中文标签；未知类型原样返回。</summary>
    public static string KindLabel(string kind) => kind.ToLowerInvariant() switch
    {
        "table" => "表",
        "view" => "视图",
        "routine" or "function" or "procedure" => "例程",
        "foreign key" or "fk" => "外键",
        "trigger" => "触发器",
        "index" => "索引",
        _ => kind,
    };

    private void Rebuild()
    {
        var groups = _hits
            .GroupBy(static hit => hit.ObjectKind + "|" + hit.ObjectSchema + "." + hit.ObjectName, StringComparer.Ordinal)
            .Select(static group =>
            {
                var ordered = group
                    .OrderBy(static hit => hit.Line)
                    .ThenBy(static hit => hit.LineText, StringComparer.Ordinal)
                    .ToArray();
                var first = group.First();
                return new UsageGroupView(first.ObjectKind, first.ObjectSchema, first.ObjectName, ordered, true);
            })
            .ToList();

        if (ShowOnlyActiveGroup && _activeGroupName is not null)
        {
            groups = groups
                .Where(group => group.QualifiedName.Equals(_activeGroupName, StringComparison.Ordinal))
                .ToList();
        }

        groups = SortMode == UsageSortMode.ByFile
            ? groups.OrderBy(static group => group.QualifiedName, StringComparer.Ordinal).ToList()
            : groups.OrderBy(static group => group.Name, StringComparer.Ordinal)
                .ThenBy(static group => group.Schema, StringComparer.Ordinal)
                .ToList();

        Groups = groups
            .Select(group => group.WithExpanded(!_collapsed.Contains(group.QualifiedName)))
            .ToArray();
    }
}
