namespace DataSurf.Desktop.Schema.Tree;

/// <summary>分组树里的一个节点：要么是文件夹，要么是来自结构树的对象引用。</summary>
internal sealed class GroupNode
{
    public GroupNode(string title, string kind, ObjectRef? reference)
    {
        Title = title;
        Kind = kind;
        Reference = reference;
    }

    /// <summary>显示名：文件夹名或对象名。</summary>
    public string Title { get; }

    /// <summary>folder / object。</summary>
    public string Kind { get; }

    /// <summary>对象引用；文件夹为 <see langword="null"/>。</summary>
    public ObjectRef? Reference { get; }

    /// <summary>父节点；根节点为 <see langword="null"/>。</summary>
    public GroupNode? Parent { get; set; }

    public List<GroupNode> Children { get; } = new();

    /// <summary>是否可作为归入目标：只有文件夹能接收子节点。</summary>
    public bool IsFolder => Kind == "folder";
}

/// <summary>分组面板的排序 / 布局口径，只影响内存态展示顺序。</summary>
internal sealed record TreeGroupingLayout(bool SortByName, bool SortByType, bool FoldersFirst);

/// <summary>
/// 结构树分组的内存态模型：文件夹、对象归属、同级顺序与缩进层级都在这份模型里改。
/// 只保存在当前会话内存，重启后不保留；不回写数据库目录。
/// </summary>
internal sealed class TreeGroupingModel
{
    private readonly List<GroupNode> _roots = new();

    /// <summary>根层级节点。</summary>
    public IReadOnlyList<GroupNode> Roots => _roots;

    /// <summary>用结构树已加载对象重建对象节点；已建文件夹保留。</summary>
    public void Load(IEnumerable<ObjectRef> references)
    {
        var folders = _roots.Where(static node => node.IsFolder).ToList();
        _roots.Clear();
        _roots.AddRange(folders);
        foreach (var reference in references)
        {
            _roots.Add(new GroupNode(reference.Name, "object", reference));
        }
    }

    /// <summary>在指定父节点下新建文件夹；父为空时挂到根层级。</summary>
    public GroupNode AddFolder(string title, GroupNode? parent)
    {
        var folder = new GroupNode(title, "folder", null);
        Attach(folder, parent);
        return folder;
    }

    /// <summary>把对象节点归入指定文件夹；目标必须是文件夹。</summary>
    public bool MoveToGroup(GroupNode node, GroupNode folder)
    {
        if (!folder.IsFolder || ReferenceEquals(node, folder))
        {
            return false;
        }

        Detach(node);
        Attach(node, folder);
        return true;
    }

    /// <summary>把节点移到根层级（顶层）。</summary>
    public void MoveToTopLevel(GroupNode node)
    {
        Detach(node);
        Attach(node, null);
    }

    /// <summary>同级内上移一位；已在最前返回 <see langword="false"/>。</summary>
    public bool ShiftUp(GroupNode node) => ShiftSibling(node, -1);

    /// <summary>同级内下移一位；已在最后返回 <see langword="false"/>。</summary>
    public bool ShiftDown(GroupNode node) => ShiftSibling(node, 1);

    /// <summary>降级（左移）：从当前父节点移到祖父节点下，位置跟随原父节点。</summary>
    public bool ShiftLeft(GroupNode node)
    {
        var parent = node.Parent;
        var grandparent = parent?.Parent;
        if (parent is null || grandparent is null)
        {
            return false;
        }

        var index = grandparent.Children.IndexOf(parent);
        Detach(node);
        Attach(node, grandparent);
        grandparent.Children.Remove(node);
        grandparent.Children.Insert(Math.Clamp(index + 1, 0, grandparent.Children.Count), node);
        return true;
    }

    /// <summary>缩进（右移）：归入前一个同级文件夹；前面没有文件夹返回 <see langword="false"/>。</summary>
    public bool ShiftRight(GroupNode node)
    {
        var siblings = node.Parent is { } parent ? parent.Children : _roots;
        var index = siblings.IndexOf(node);
        if (index <= 0)
        {
            return false;
        }

        var target = siblings[..index].LastOrDefault(static sibling => sibling.IsFolder);
        return target is not null && MoveToGroup(node, target);
    }

    /// <summary>按布局口径重排所有层级；文件夹置顶后再按名称 / 类型排。</summary>
    public void ApplyLayout(TreeGroupingLayout layout)
    {
        foreach (var root in _roots)
        {
            SortChildren(root.Children, layout);
        }
    }

    private static void SortChildren(List<GroupNode> children, TreeGroupingLayout layout)
    {
        var ordered = children.OrderByDescending(static node => node.IsFolder)
            .ThenBy(node => layout.SortByType ? node.Reference?.Kind ?? string.Empty : node.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(node => layout.SortByName ? node.Title : string.Empty, StringComparer.OrdinalIgnoreCase)
            .ToList();
        children.Clear();
        children.AddRange(ordered);
        foreach (var child in ordered)
        {
            SortChildren(child.Children, layout);
        }
    }

    private bool ShiftSibling(GroupNode node, int delta)
    {
        var siblings = node.Parent is { } parent ? parent.Children : _roots;
        var index = siblings.IndexOf(node);
        var target = index + delta;
        if (index < 0 || target < 0 || target >= siblings.Count)
        {
            return false;
        }

        siblings.RemoveAt(index);
        siblings.Insert(target, node);
        return true;
    }

    private void Detach(GroupNode node)
    {
        if (node.Parent is { } parent)
        {
            parent.Children.Remove(node);
            node.Parent = null;
            return;
        }

        _roots.Remove(node);
    }

    private void Attach(GroupNode node, GroupNode? parent)
    {
        if (parent is null)
        {
            _roots.Add(node);
            node.Parent = null;
            return;
        }

        parent.Children.Add(node);
        node.Parent = parent;
    }
}
