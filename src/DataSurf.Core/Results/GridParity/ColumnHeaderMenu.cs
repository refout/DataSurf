namespace DataSurf.Core.Results.GridParity;

/// <summary>
/// 列头右键菜单项（动作叶子或分组标题）。分组标题不是可点项，只把后续动作叶子归到一组。
/// <see cref="IsEffectiveEnabled"/> 为 false 时必须给出 <see cref="DisableReason"/>，
/// 不允许出现没有功能也不置灰的假按钮。
/// </summary>
/// <param name="Key">稳定标识，桌面菜单据此绑定处理器与自检断言。</param>
/// <param name="HeaderKey">菜单标题资源键；经本地化解析后即 <see cref="Header"/>。</param>
/// <param name="Enabled">规格默认是否可点击；带 <see cref="RequiresActiveOrder"/> 的项再按实时排序状态裁决。</param>
/// <param name="DisableReasonKey">置灰原因资源键；启用项为 null。</param>
/// <param name="IsGroupHeader">是否为不可点的分组标题行。</param>
/// <param name="ShortcutKey">快捷键 / 手势提示资源键；无提示为 null。</param>
/// <param name="HasSubmenu">是否带子菜单（箭头占位）；子菜单条目未落地时按置灰处理并写明原因。</param>
/// <param name="RequiresActiveOrder">是否要求当前存在生效排序才可点；无排序时整条置灰。</param>
/// <param name="children">分组标题下的动作叶子；动作叶子为空列表。</param>
public sealed record ColumnHeaderMenuItem(
    string Key,
    string HeaderKey,
    bool Enabled,
    string? DisableReasonKey,
    bool IsGroupHeader = false,
    string? ShortcutKey = null,
    bool HasSubmenu = false,
    bool RequiresActiveOrder = false,
    IReadOnlyList<ColumnHeaderMenuItem>? children = null)
{
    /// <summary>当前语言下的菜单显示文案。</summary>
    public string Header => Locale.Get(HeaderKey);

    /// <summary>置灰原因；启用项为 null。</summary>
    public string? DisableReason => DisableReasonKey is null ? null : Locale.Get(DisableReasonKey);

    /// <summary>快捷键 / 手势提示文案；无提示为 null。</summary>
    public string? Shortcut => ShortcutKey is null ? null : Locale.Get(ShortcutKey);

    /// <summary>分组标题下的子项；动作叶子为空列表。</summary>
    public IReadOnlyList<ColumnHeaderMenuItem> Children { get; } = children ?? [];

    /// <summary>按实时排序状态裁决是否可点：分组标题永不可点；要求生效排序的项在无排序时置灰。</summary>
    public bool IsEffectiveEnabled(bool hasActiveOrder) =>
        !IsGroupHeader && Enabled && (!RequiresActiveOrder || hasActiveOrder);

    /// <summary>
    /// 列头右键菜单固定顺序（DataGrip 2026.3 实拍 15 个顶层行 + 2 个分组标题）。
    /// 顶层行：9 个动作 + 2 个分组标题 + 4 个组内动作 + 4 个动作；桌面接线必须保持这个顺序。
    /// </summary>
    public static IReadOnlyList<ColumnHeaderMenuItem> Items { get; } =
    [
        new("CopyColumnName", "Grid Column Copy Name", true, null),
        new("SelectColumn", "Grid Column Select", true, null, ShortcutKey: "Grid Shortcut Select Column"),
        new("FreezeColumn", "Grid Column Pin", true, null),
        new("FreezeThroughColumn", "Grid Column Pin Through", true, null),
        new("HideColumn", "Grid Column Hide", true, null),
        new("HideOtherColumns", "Grid Column Hide Others", true, null),
        new("ManageColumns", "Grid Column Manage", true, null, ShortcutKey: "Grid Shortcut Manage Columns"),
        new("action.FitColumnWidthToViewport", "Grid Column Fit To Viewport", true, null),
        new("action.ResetColumnsWidth", "Grid Column Reset Width", true, null, ShortcutKey: "Grid Shortcut Reset Column Width"),
        new("OrderByGroup", "Grid Column Group Order By", true, null, IsGroupHeader: true, children:
        [
            new("OrderAscending", "Grid Column Ascending", true, null, ShortcutKey: "Grid Shortcut Order Ascending"),
            new("OrderDescending", "Grid Column Descending", true, null, ShortcutKey: "Grid Shortcut Order Descending"),
        ]),
        new("AddToOrderByGroup", "Grid Column Group Add To Order By", true, null, IsGroupHeader: true, children:
        [
            new("action.Console.TableResult.ColumnSortAddAsc", "Grid Column Ascending", true, null, ShortcutKey: "Grid Shortcut Add Ascending"),
            new("action.Console.TableResult.ColumnSortAddDesc", "Grid Column Descending", true, null, ShortcutKey: "Grid Shortcut Add Descending"),
        ]),
        new("action.Console.TableResult.ColumnLocalFilter", "Grid Column Local Filter", true, null),
        new("action.Console.TableResult.ColumnSortReset", "Grid Column Clear Sort", true, "Grid Column Clear Sort Disabled Reason",
            ShortcutKey: "Grid Shortcut Clear Sort", RequiresActiveOrder: true),
        new("action.Console.TableResult.ChangeColumnLanguage", "Grid Column Highlight Language", false, "Grid Column Highlight Language Disabled Reason"),
        new("ChangeDisplayType", "Grid Column Change Display Type", false,
            "Grid Column Change Display Type Disabled Reason", HasSubmenu: true),
    ];

    /// <summary>递归展开全部动作叶子（不含分组标题），顺序按菜单深度优先遍历。</summary>
    public static IReadOnlyList<ColumnHeaderMenuItem> AllLeaves { get; } = Flatten(Items);

    private static IReadOnlyList<ColumnHeaderMenuItem> Flatten(IReadOnlyList<ColumnHeaderMenuItem> nodes)
    {
        var leaves = new List<ColumnHeaderMenuItem>();
        foreach (var node in nodes)
        {
            if (node.IsGroupHeader)
            {
                leaves.AddRange(Flatten(node.Children));
            }
            else
            {
                leaves.Add(node);
            }
        }

        return leaves;
    }
}
