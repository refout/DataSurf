using DataSurf.Core.Schema;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Workspace;

/// <summary>用法结果排序口径：按对象名或按所在文件（限定名）。</summary>
public enum UsageSortMode
{
    /// <summary>组内与组间都按对象名排序。</summary>
    ByObject,

    /// <summary>组间按限定名（schema.object）排序。</summary>
    ByFile,
}

/// <summary>查找用法分组方式（对标 DataGrip Find Usages 工具窗的分组下拉）。</summary>
public enum UsageGroupingMode
{
    /// <summary>默认：按被引用对象分组。</summary>
    Object,

    /// <summary>按目录（schema）分组。</summary>
    Directory,

    /// <summary>按目录结构分层分组。</summary>
    DirectoryStructure,

    /// <summary>按文件结构（对象 → 访问类型）分组。</summary>
    FileStructure,

    /// <summary>折叠模块层：扁平叶子列表，不建中间分组。</summary>
    FlattenModules,

    /// <summary>按模块（对象类型）分组。</summary>
    Module,

    /// <summary>按作用域（目录依赖 / 正文定义）分组。</summary>
    Scope,

    /// <summary>按用法类型（注释 / 导入 / 读写访问）分组。</summary>
    UsageType,

    /// <summary>分组标签只显示对象短名，不带全路径。</summary>
    ShortFilePath,
}

/// <summary>查找用法过滤开关类别。</summary>
public enum UsageFilterKind
{
    /// <summary>注释引用。</summary>
    Comments,

    /// <summary>数据库自动生成对象的引用。</summary>
    GeneratedCode,

    /// <summary>导入 / 引用声明子句。</summary>
    Imports,

    /// <summary>读访问引用。</summary>
    ReadAccess,

    /// <summary>写访问引用。</summary>
    WriteAccess,
}

/// <summary>五条结果过滤开关；默认全部打开。</summary>
internal sealed class UsageFilters
{
    public bool ShowComments { get; set; } = true;

    public bool ShowGeneratedCode { get; set; } = true;

    public bool ShowImports { get; set; } = true;

    public bool ShowReadAccess { get; set; } = true;

    public bool ShowWriteAccess { get; set; } = true;
}

/// <summary>一条最近查找用法记录：目标对象、时间与当时命中数。</summary>
public sealed record UsageRecentEntry(string Container, string Name, DateTimeOffset At, int HitCount);

/// <summary>
/// 用法结果的纯逻辑模型：过滤、分组树、折叠排序、排除 / 包含 / 移除与最近查找
/// 都在这里完成，不依赖 Avalonia 控件，便于单测覆盖。
/// </summary>
internal sealed class UsageResultModel
{
    private readonly IReadOnlyList<UsageHit> _hits;
    private readonly HashSet<string> _excluded = new(StringComparer.Ordinal);
    private readonly HashSet<string> _removed = new(StringComparer.Ordinal);
    private readonly List<UsageRecentEntry> _recent = new();

    public UsageResultModel(IReadOnlyList<UsageHit> hits)
    {
        _hits = hits ?? Array.Empty<UsageHit>();
        Rebuild();
    }

    public UsageSortMode SortMode { get; private set; } = UsageSortMode.ByObject;

    public UsageGroupingMode Grouping { get; private set; } = UsageGroupingMode.Object;

    public UsageFilters Filters { get; } = new();

    /// <summary>原始命中数（过滤 / 排除 / 移除之前）。</summary>
    public int TotalCount => _hits.Count;

    /// <summary>通过五条过滤开关后的命中数（尚未计排除 / 移除）。</summary>
    public int FilteredCount => VisibleHits.Count;

    /// <summary>当前可见命中数。</summary>
    public int VisibleCount => VisibleHits.Count;

    /// <summary>当前顶层分组数。</summary>
    public int GroupCount => Tree.Count;

    public IReadOnlyList<UsageHit> VisibleHits { get; private set; } = Array.Empty<UsageHit>();

    public IReadOnlyList<UsageTreeNode> Tree { get; private set; } = Array.Empty<UsageTreeNode>();

    public IReadOnlyList<UsageRecentEntry> Recent => _recent;

    /// <summary>切换排序口径并重建视图。</summary>
    public void CycleSortMode()
    {
        SortMode = SortMode == UsageSortMode.ByObject ? UsageSortMode.ByFile : UsageSortMode.ByObject;
        Rebuild();
    }

    /// <summary>设置过滤开关并重建视图。</summary>
    public void SetFilter(UsageFilterKind kind, bool value)
    {
        switch (kind)
        {
            case UsageFilterKind.Comments:
                Filters.ShowComments = value;
                break;
            case UsageFilterKind.GeneratedCode:
                Filters.ShowGeneratedCode = value;
                break;
            case UsageFilterKind.Imports:
                Filters.ShowImports = value;
                break;
            case UsageFilterKind.ReadAccess:
                Filters.ShowReadAccess = value;
                break;
            case UsageFilterKind.WriteAccess:
                Filters.ShowWriteAccess = value;
                break;
        }

        Rebuild();
    }

    /// <summary>切换分组方式并重建结果树。</summary>
    public void SetGrouping(UsageGroupingMode mode)
    {
        Grouping = mode;
        Rebuild();
    }

    /// <summary>排除选中节点及其整棵子树；计数随之下降，Include 可恢复。</summary>
    public void ExcludeNode(UsageTreeNode? node)
    {
        if (node is null)
        {
            return;
        }

        foreach (var key in CollectLeafKeys(node))
        {
            _excluded.Add(key);
        }

        Rebuild();
    }

    /// <summary>把先前排除的节点 / 子树恢复回结果集。</summary>
    public void IncludeNode(UsageTreeNode? node)
    {
        if (node is null)
        {
            return;
        }

        foreach (var key in CollectLeafKeys(node))
        {
            _excluded.Remove(key);
        }

        Rebuild();
    }

    /// <summary>把选中节点 / 子树从结果集移除；重跑搜索后才会回来。</summary>
    public void RemoveNode(UsageTreeNode? node)
    {
        if (node is null)
        {
            return;
        }

        foreach (var key in CollectLeafKeys(node))
        {
            _removed.Add(key);
        }

        Rebuild();
    }

    /// <summary>记录一次最近查找用法。</summary>
    public void RecordRecent(string container, string name)
    {
        _recent.RemoveAll(entry => entry.Container.Equals(container, StringComparison.Ordinal)
            && entry.Name.Equals(name, StringComparison.Ordinal));
        _recent.Insert(0, new UsageRecentEntry(container, name, DateTimeOffset.Now, TotalCount));
        if (_recent.Count > 10)
        {
            _recent.RemoveRange(10, _recent.Count - 10);
        }
    }

    /// <summary>从既有设置恢复过滤 / 分组选择。</summary>
    public void ApplySettings(UiSettings settings)
    {
        Filters.ShowComments = settings.UsageFilterComments;
        Filters.ShowGeneratedCode = settings.UsageFilterGeneratedCode;
        Filters.ShowImports = settings.UsageFilterImports;
        Filters.ShowReadAccess = settings.UsageFilterReadAccess;
        Filters.ShowWriteAccess = settings.UsageFilterWriteAccess;
        Grouping = ParseGrouping(settings.UsageGrouping);
        Rebuild();
    }

    /// <summary>把过滤 / 分组选择与最近查找写回设置。</summary>
    public void WriteSettings(UiSettings settings)
    {
        settings.UsageFilterComments = Filters.ShowComments;
        settings.UsageFilterGeneratedCode = Filters.ShowGeneratedCode;
        settings.UsageFilterImports = Filters.ShowImports;
        settings.UsageFilterReadAccess = Filters.ShowReadAccess;
        settings.UsageFilterWriteAccess = Filters.ShowWriteAccess;
        settings.UsageGrouping = Grouping.ToString();
        settings.UsageRecent = _recent
            .Select(entry => entry.Container + ":" + entry.Name + ":" + entry.HitCount.ToString()
                + ":" + entry.At.ToString("O"))
            .ToList();
    }

    /// <summary>节点键：schema|object|line|lineText。</summary>
    public static string HitKey(UsageHit hit) =>
        hit.ObjectSchema + "|" + hit.ObjectName + "|" + hit.Line + "|" + hit.LineText;

    /// <summary>类型到标签；未知类型原样返回。</summary>
    public static string KindLabel(string kind) => kind.ToLowerInvariant() switch
    {
        "table" => Ui.T("Kind Table"),
        "view" => Ui.T("Kind View"),
        "routine" or "function" or "procedure" => Ui.T("Kind Routine"),
        "foreign key" or "fk" => Ui.T("Kind Foreign Key"),
        "trigger" => Ui.T("Kind Trigger"),
        "index" => Ui.T("Kind Index"),
        _ => kind,
    };

    private static UsageGroupingMode ParseGrouping(string? value) => value?.ToLowerInvariant() switch
    {
        "directory" => UsageGroupingMode.Directory,
        "directorystructure" => UsageGroupingMode.DirectoryStructure,
        "filestructure" => UsageGroupingMode.FileStructure,
        "flattenmodules" => UsageGroupingMode.FlattenModules,
        "module" => UsageGroupingMode.Module,
        "scope" => UsageGroupingMode.Scope,
        "usagetype" => UsageGroupingMode.UsageType,
        "shortfilepath" => UsageGroupingMode.ShortFilePath,
        _ => UsageGroupingMode.Object,
    };

    private bool PassesFilters(UsageHit hit) =>
        (Filters.ShowComments || !hit.IsComment)
        && (Filters.ShowGeneratedCode || !hit.IsGenerated)
        && (Filters.ShowImports || !hit.IsImport)
        && (Filters.ShowReadAccess || hit.Access != "read")
        && (Filters.ShowWriteAccess || hit.Access != "write");

    private void Rebuild()
    {
        VisibleHits = _hits
            .Where(PassesFilters)
            .Where(hit => !_excluded.Contains(HitKey(hit)))
            .Where(hit => !_removed.Contains(HitKey(hit)))
            .ToList();
        Tree = UsageTreeBuilder.Build(VisibleHits, Grouping);
    }

    private static IEnumerable<string> CollectLeafKeys(UsageTreeNode node)
    {
        if (node.IsLeaf)
        {
            yield return node.Key;
            yield break;
        }

        foreach (var child in node.Children)
        {
            foreach (var key in CollectLeafKeys(child))
            {
                yield return key;
            }
        }
    }
}
