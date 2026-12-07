namespace DataSurf.Desktop.Workspace.Bookmarks;

/// <summary>书签类型（分组标签）：名称、标记色与所属分组。</summary>
internal sealed record BookmarkTypeRecord(string Id, string Name, string Color, string Group)
{
    /// <summary>受保护的内置类型，不能删除，避免书签失去归属。</summary>
    public bool IsProtected => Id.Equals(DefaultId, StringComparison.Ordinal);

    public const string DefaultId = "default";
}

/// <summary>
/// 书签类型 / 分组管理模型：新建类型、改色、改分组、删除与重写归属都在这里落地，
/// <see cref="BookmarksListView"/> 按类型取标记色与分组展示。默认类型受保护不可删。
/// </summary>
internal sealed class BookmarkTypeModel
{
    /// <summary>进程内共享的默认模型；外壳书签窗与管理面板共用这一份。</summary>
    public static BookmarkTypeModel Default { get; } = new();

    private readonly List<BookmarkTypeRecord> _types =
    [
        new BookmarkTypeRecord(BookmarkTypeRecord.DefaultId, "书签", "#3574F0", "默认"),
        new BookmarkTypeRecord("todo", "待办", "#D6AE58", "标记"),
        new BookmarkTypeRecord("important", "重要", "#DB5C5C", "标记"),
    ];

    /// <summary>类型清单，按名排序返回。</summary>
    public IReadOnlyList<BookmarkTypeRecord> Types =>
        _types.OrderBy(static type => type.Name, StringComparer.OrdinalIgnoreCase).ToArray();

    /// <summary>类型清单有变化时触发，供书签列表窗刷新展示。</summary>
    public event Action? Changed;

    /// <summary>新建类型；重名返回 <see langword="null"/>。</summary>
    public BookmarkTypeRecord? Create(string name, string color, string group)
    {
        name = (name ?? string.Empty).Trim();
        if (name.Length == 0 || ExistsName(name))
        {
            return null;
        }

        var record = new BookmarkTypeRecord(
            Guid.NewGuid().ToString("N")[..8],
            name,
            NormalizeColor(color),
            string.IsNullOrWhiteSpace(group) ? "默认" : group.Trim());
        _types.Add(record);
        RaiseChanged();
        return record;
    }

    /// <summary>重命名类型；找不到或重名返回 <see langword="false"/>。</summary>
    public bool Rename(string id, string name)
    {
        name = (name ?? string.Empty).Trim();
        var index = IndexOf(id);
        if (index < 0 || name.Length == 0 || ExistsName(name, id))
        {
            return false;
        }

        _types[index] = _types[index] with { Name = name };
        RaiseChanged();
        return true;
    }

    /// <summary>修改类型标记色。</summary>
    public bool SetColor(string id, string color)
    {
        var index = IndexOf(id);
        if (index < 0)
        {
            return false;
        }

        _types[index] = _types[index] with { Color = NormalizeColor(color) };
        RaiseChanged();
        return true;
    }

    /// <summary>修改类型所属分组。</summary>
    public bool SetGroup(string id, string group)
    {
        var index = IndexOf(id);
        if (index < 0)
        {
            return false;
        }

        _types[index] = _types[index] with { Group = string.IsNullOrWhiteSpace(group) ? "默认" : group.Trim() };
        RaiseChanged();
        return true;
    }

    /// <summary>删除类型；内置默认类型与不存在的类型返回 <see langword="false"/>。</summary>
    public bool Delete(string id)
    {
        var index = IndexOf(id);
        if (index < 0 || _types[index].IsProtected)
        {
            return false;
        }

        _types.RemoveAt(index);
        RaiseChanged();
        return true;
    }

    /// <summary>按 id 取类型；找不到返回默认类型。</summary>
    public BookmarkTypeRecord Find(string? id)
    {
        var index = IndexOf(id);
        return index >= 0 ? _types[index] : _types[0];
    }

    /// <summary>把一条书签改挂到指定类型，返回带类型信息的新条目。</summary>
    public BookmarkEntry AssignType(BookmarkEntry entry, string typeId)
    {
        var type = Find(typeId);
        return entry with
        {
            TypeId = type.Id,
            TypeColor = type.Color,
            Group = type.Group,
        };
    }

    private int IndexOf(string? id) =>
        _types.FindIndex(type => type.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    private bool ExistsName(string name, string? excludeId = null) =>
        _types.Any(type => type.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
                           && !type.Id.Equals(excludeId, StringComparison.OrdinalIgnoreCase));

    private static string NormalizeColor(string color) =>
        string.IsNullOrWhiteSpace(color) ? "#3574F0" : color.Trim();

    private void RaiseChanged() => Changed?.Invoke();
}
