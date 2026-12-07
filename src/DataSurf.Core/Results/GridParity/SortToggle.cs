namespace DataSurf.Core.Results.GridParity;

/// <summary>排序触发来源，决定同列再次触发时是否允许翻转方向。</summary>
public enum SortTriggerKind
{
    /// <summary>显式指定方向：Alt+双击降序、右键升/降序菜单、面板排序按钮；按请求方向落，不翻转。</summary>
    Explicit,

    /// <summary>Alt+单击（列头 Enter 路径）：同列已存在且请求方向与当前一致时翻为相反方向。</summary>
    ToggleClick,

    /// <summary>
    /// 列头排序图标裸点：不叠加，先清掉其它列的排序再落本列；同列再点在同一方向上翻转。
    /// 对应 DataGrip「默认每次点击发新 ORDER BY、不叠加」的口径。
    /// </summary>
    ReplaceClick,
}

/// <summary>同列再次排序的方向裁决纯规则；本页本地排序与回库 ORDER BY 共用，避免两处口径分叉。</summary>
public static class SortToggle
{
    /// <summary>
    /// 裁决最终方向。仅 <see cref="SortTriggerKind.ToggleClick"/> 与 <see cref="SortTriggerKind.ReplaceClick"/>
    /// 允许翻转：同列已存在且请求方向与当前一致时取相反方向；请求方向不同、或是显式触发、或是首次排序，都按请求方向落。
    /// </summary>
    /// <param name="currentDescending">该列当前是否降序；未排过序为 null。</param>
    /// <param name="requestedDescending">触发请求时的方向。</param>
    /// <param name="kind">触发来源。</param>
    public static bool Resolve(bool? currentDescending, bool requestedDescending, SortTriggerKind kind)
    {
        var toggleable = kind is SortTriggerKind.ToggleClick or SortTriggerKind.ReplaceClick;
        if (toggleable
            && currentDescending is { } current
            && current == requestedDescending)
        {
            return !current;
        }

        return requestedDescending;
    }
}
