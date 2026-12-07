namespace DataSurf.Core.Results.GridParity;

/// <summary>
/// 列头右键菜单项。<see cref="Enabled"/> 为 false 时必须给出 <see cref="DisableReason"/>，
/// 不允许出现没有功能也不置灰的假按钮。
/// </summary>
/// <param name="Key">稳定标识，桌面菜单据此绑定处理器与自检断言。</param>
/// <param name="HeaderKey">菜单标题资源键；经本地化解析后即 <see cref="Header"/>。</param>
/// <param name="Enabled">当前是否可点击。</param>
/// <param name="DisableReasonKey">置灰原因资源键；启用项为 null。</param>
public sealed record ColumnHeaderMenuItem(string Key, string HeaderKey, bool Enabled, string? DisableReasonKey)
{
    /// <summary>当前语言下的菜单显示文案。</summary>
    public string Header => Locale.Get(HeaderKey);

    /// <summary>置灰原因；启用项为 null。</summary>
    public string? DisableReason => DisableReasonKey is null ? null : Locale.Get(DisableReasonKey);

    /// <summary>
    /// 列头右键菜单固定顺序，共 17 项；桌面接线必须保持这个顺序。
    /// 与 DataGrip 2026.3 截图清点的 16 条动作项差 1 项：保留置灰的 <c>PivotValues</c>（列值透视图），
    /// DG 该菜单留存截图未见对应 action，是否删除待用户裁定。
    /// </summary>
    public static IReadOnlyList<ColumnHeaderMenuItem> Items { get; } =
    [
        new("CopyColumnName", "Grid Column Copy Name", true, null),
        new("SelectColumn", "Grid Column Select", true, null),
        new("FreezeColumn", "Grid Column Pin", true, null),
        new("FreezeThroughColumn", "Grid Column Pin Through", true, null),
        new("HideColumn", "Grid Column Hide", true, null),
        new("HideOtherColumns", "Grid Column Hide Others", true, null),
        new("ManageColumns", "Grid Column Manage", false, "Grid Column Manage Disabled Reason"),
        new("PivotValues", "Grid Column Pivot Values", false, "Grid Column Pivot Disabled Reason"),
        new("ResetColumnWidth", "Grid Column Reset Width", true, null),
        new("FitColumnWidthToViewport", "Grid Column Fit To Viewport", true, null),
        new("OrderAscending", "Grid Column Order Ascending", true, null),
        new("OrderDescending", "Grid Column Order Descending", true, null),
        new("AddToOrderByAscending", "Grid Column Add To Order By Ascending", true, null),
        new("AddToOrderByDescending", "Grid Column Add To Order By Descending", true, null),
        new("LocalFilter", "Grid Column Local Filter", true, null),
        new("ClearSort", "Grid Column Clear Sort", true, null),
        new("HighlightLanguage", "Grid Column Highlight Language", false, "Grid Column Highlight Language Disabled Reason"),
    ];
}
