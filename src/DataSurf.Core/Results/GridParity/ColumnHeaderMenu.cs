namespace DataSurf.Core.Results.GridParity;

/// <summary>
/// 列头右键菜单项。<see cref="Enabled"/> 为 false 时必须给出 <see cref="DisableReason"/>，
/// 不允许出现没有功能也不置灰的假按钮。
/// </summary>
/// <param name="Key">稳定标识，桌面菜单据此绑定处理器与自检断言。</param>
/// <param name="Header">显示文案，按 DataGrip 2026.3 实拍口径。</param>
/// <param name="Enabled">当前是否可点击。</param>
/// <param name="DisableReason">置灰原因；启用项为 null。</param>
public sealed record ColumnHeaderMenuItem(string Key, string Header, bool Enabled, string? DisableReason)
{
    /// <summary>
    /// 列头右键菜单固定顺序，共 17 项；桌面接线必须保持这个顺序。
    /// 与 DataGrip 2026.3 截图清点的 16 条动作项差 1 项：保留置灰的 <c>PivotValues</c>（列值透视图），
    /// DG 该菜单留存截图未见对应 action，是否删除待用户裁定。
    /// </summary>
    public static IReadOnlyList<ColumnHeaderMenuItem> Items { get; } =
    [
        new("CopyColumnName", "复制列名称", true, null),
        new("SelectColumn", "选择列", true, null),
        new("FreezeColumn", "固定列", true, null),
        new("FreezeThroughColumn", "将列及之前的列固定", true, null),
        new("HideColumn", "隐藏列", true, null),
        new("HideOtherColumns", "隐藏其他列", true, null),
        new("ManageColumns", "管理列", false, "列管理面板尚未接入，待桌面 UI 槽位补齐"),
        new("PivotValues", "列值透视图", false, "透视图视图尚未接入，待桌面 UI 槽位补齐"),
        new("ResetColumnWidth", "重置列宽", true, null),
        new("FitColumnWidthToViewport", "使列适应窗口", true, null),
        new("OrderAscending", "ORDER BY 升序", true, null),
        new("OrderDescending", "ORDER BY 降序", true, null),
        new("AddToOrderByAscending", "添加到 ORDER BY 升序", true, null),
        new("AddToOrderByDescending", "添加到 ORDER BY 降序", true, null),
        new("LocalFilter", "设置本地筛选器…", true, null),
        new("ClearSort", "清除排序", true, null),
        new("HighlightLanguage", "设置高亮显示语言", false, "当前列语言仅作文本着色，尚未提供语言切换入口"),
    ];
}
