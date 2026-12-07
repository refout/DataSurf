namespace DataSurf.Desktop.Workspace.ProjectView;

/// <summary>项目视图节点类型：连接、schema、表、视图、例程与其他对象。</summary>
internal enum ProjectNodeKind
{
    Connection,
    Schema,
    Table,
    View,
    Routine,
    Other,
}

/// <summary>树内排序口径：按对象名，或先按类型分组再按名。</summary>
internal enum ProjectSortMode
{
    Name,
    Type,
}

/// <summary>项目视图的展示选项，逐条对应附录 A 里可落地的 ProjectView.* 开关动作。</summary>
internal sealed class ProjectViewOptions
{
    /// <summary>隐藏没有任何对象的 schema（ProjectView.HideEmptyMiddlePackages 的关系库口径：空 schema）。</summary>
    public bool HideEmptySchemas { get; set; }

    /// <summary>容器（连接/schema）始终排在对象前面（ProjectView.FoldersAlwaysOnTop）。</summary>
    public bool FoldersAlwaysOnTop { get; set; } = true;

    /// <summary>选中树节点时打开对应源对象（ProjectView.AutoscrollToSource）。</summary>
    public bool AutoscrollToSource { get; set; }

    /// <summary>编辑器当前对象变化时回写树选中（ProjectView.AutoscrollFromSource）。</summary>
    public bool AutoscrollFromSource { get; set; }

    /// <summary>单击容器节点即展开/收起（ProjectView.OpenDirectoriesWithSingleClick）。</summary>
    public bool OpenDirectoriesWithSingleClick { get; set; }

    /// <summary>当前排序口径（ProjectView.SortByName / ProjectView.SortByType）。</summary>
    public ProjectSortMode SortMode { get; set; } = ProjectSortMode.Name;
}

/// <summary>
/// 项目视图树节点。面板把模型节点映射成 TreeViewItem；
/// 过滤命中、排序比较、类型归类都是不依赖 Avalonia 的纯逻辑，可直接单测。
/// </summary>
internal sealed class ProjectNode
{
    public ProjectNode(
        ProjectNodeKind kind,
        string name,
        string? container = null,
        string? objectName = null,
        string? rawKind = null)
    {
        Kind = kind;
        Name = name;
        Container = container;
        ObjectName = objectName;
        RawKind = rawKind;
    }

    public ProjectNodeKind Kind { get; }

    public string Name { get; }

    public string? Container { get; }

    public string? ObjectName { get; }

    public string? RawKind { get; }

    public List<ProjectNode> Children { get; } = new();

    /// <summary>过滤后是否可见；ApplyFilter 统一回写。</summary>
    public bool Visible { get; set; } = true;

    /// <summary>展开状态；面板与模型双向同步。</summary>
    public bool IsExpanded { get; set; }

    /// <summary>是否为可展开的容器节点。</summary>
    public bool IsContainer => Kind is ProjectNodeKind.Connection or ProjectNodeKind.Schema;
}

/// <summary>项目视图模型：根节点集合、过滤、排序与查找。</summary>
internal sealed class ProjectViewModel
{
    private static readonly StringComparer NameComparer = StringComparer.OrdinalIgnoreCase;

    public ProjectViewOptions Options { get; } = new();

    public List<ProjectNode> Roots { get; } = new();

    /// <summary>把 provider 给的对象类型归到项目视图的节点类型。</summary>
    public static ProjectNodeKind Classify(string? rawKind) =>
        (rawKind ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "table" => ProjectNodeKind.Table,
            "view" => ProjectNodeKind.View,
            "function" or "procedure" => ProjectNodeKind.Routine,
            _ => ProjectNodeKind.Other,
        };

    /// <summary>
    /// 大小写不敏感的 `*` 通配匹配：`*` 匹配任意段，空模式匹配全部。
    /// 经典双指针回溯，不拼正则，避免 AOT 下正则编译路径。
    /// </summary>
    public static bool WildcardMatch(string text, string pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return true;
        }

        // 不含通配符时按子串包含匹配，和结构树过滤口径一致；含 * 才走 glob 回溯。
        if (!pattern.Contains('*'))
        {
            return (text ?? string.Empty).Contains(pattern, StringComparison.OrdinalIgnoreCase);
        }

        var source = (text ?? string.Empty).AsSpan();
        var token = pattern.AsSpan();
        int sourceIndex = 0;
        int tokenIndex = 0;
        int starIndex = -1;
        int matchIndex = 0;

        while (sourceIndex < source.Length)
        {
            if (tokenIndex < token.Length
                && char.ToLowerInvariant(token[tokenIndex]) == char.ToLowerInvariant(source[sourceIndex]))
            {
                sourceIndex++;
                tokenIndex++;
            }
            else if (tokenIndex < token.Length && token[tokenIndex] == '*')
            {
                starIndex = tokenIndex;
                matchIndex = sourceIndex;
                tokenIndex++;
            }
            else if (starIndex >= 0)
            {
                tokenIndex = starIndex + 1;
                matchIndex++;
                sourceIndex = matchIndex;
            }
            else
            {
                return false;
            }
        }

        while (tokenIndex < token.Length && token[tokenIndex] == '*')
        {
            tokenIndex++;
        }

        return tokenIndex == token.Length;
    }

    /// <summary>按名字深查第一个命中节点。</summary>
    public ProjectNode? FindByName(string name) =>
        Roots.SelectMany(Walk).FirstOrDefault(node => NameComparer.Equals(node.Name, name));

    /// <summary>按 schema + 对象名深查对象节点。</summary>
    public ProjectNode? FindObject(string container, string name) =>
        Roots.SelectMany(Walk).FirstOrDefault(node =>
            node.ObjectName is not null
            && NameComparer.Equals(node.ObjectName, name)
            && NameComparer.Equals(node.Container ?? string.Empty, container));

    /// <summary>
    /// 应用过滤：节点自身命中或任一后代命中即可见；返回可见对象节点数。
    /// 空模式时全部可见。
    /// </summary>
    public int ApplyFilter(string? pattern)
    {
        var token = (pattern ?? string.Empty).Trim();
        foreach (var root in Roots)
        {
            ApplyNode(root, token);
        }

        return Roots.Sum(CountVisible);

        static bool ApplyNode(ProjectNode node, string filter)
        {
            var selfMatch = filter.Length == 0 || WildcardMatch(node.Name, filter);
            var childMatch = false;
            foreach (var child in node.Children)
            {
                if (ApplyNode(child, filter))
                {
                    childMatch = true;
                }
            }

            node.Visible = selfMatch || childMatch;
            return node.Visible;
        }

        static int CountVisible(ProjectNode node)
        {
            var count = node.IsContainer ? 0 : (node.Visible ? 1 : 0);
            foreach (var child in node.Children)
            {
                count += CountVisible(child);
            }

            return count;
        }
    }

    /// <summary>当前可见对象节点总数；面板摘要与自检回读共用。</summary>
    public int VisibleObjectCount() => Roots.Sum(CountVisible);

    private static int CountVisible(ProjectNode node)
    {
        var count = node.IsContainer ? 0 : (node.Visible ? 1 : 0);
        foreach (var child in node.Children)
        {
            count += CountVisible(child);
        }

        return count;
    }

    /// <summary>按当前选项重排各层子节点；容器置顶与排序口径都在这里落地。</summary>
    public void SortAll()
    {
        foreach (var root in Roots)
        {
            SortChildren(root);
        }
    }

    private void SortChildren(ProjectNode node)
    {
        var children = node.Children;
        children.Sort(Compare);
        foreach (var child in children)
        {
            SortChildren(child);
        }
    }

    private int Compare(ProjectNode first, ProjectNode second)
    {
        if (Options.FoldersAlwaysOnTop && first.IsContainer != second.IsContainer)
        {
            return first.IsContainer ? -1 : 1;
        }

        if (Options.SortMode == ProjectSortMode.Type)
        {
            var typeOrder = KindRank(first.Kind).CompareTo(KindRank(second.Kind));
            if (typeOrder != 0)
            {
                return typeOrder;
            }
        }

        return NameComparer.Compare(first.Name, second.Name);
    }

    private static int KindRank(ProjectNodeKind kind) => kind switch
    {
        ProjectNodeKind.Table => 0,
        ProjectNodeKind.View => 1,
        ProjectNodeKind.Routine => 2,
        ProjectNodeKind.Other => 3,
        _ => 4,
    };

    private static IEnumerable<ProjectNode> Walk(ProjectNode node)
    {
        yield return node;
        foreach (var child in node.Children)
        {
            foreach (var nested in Walk(child))
            {
                yield return nested;
            }
        }
    }
}
