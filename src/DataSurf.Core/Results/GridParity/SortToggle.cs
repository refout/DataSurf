namespace DataSurf.Core.Results.GridParity;

/// <summary>排序触发来源，决定同列再次触发时是否允许翻转方向。</summary>
public enum SortTriggerKind
{
    /// <summary>显式指定方向：Alt+双击降序、右键升/降序菜单、面板排序按钮；按请求方向落，不翻转。</summary>
    Explicit,

    /// <summary>Alt+单击（列头 Enter 路径）：同列已存在且请求方向与当前一致时翻为相反方向。</summary>
    ToggleClick,
}

/// <summary>同列再次排序的方向裁决纯规则；本页本地排序与回库 ORDER BY 共用，避免两处口径分叉。</summary>
public static class SortToggle
{
    /// <summary>
    /// 裁决最终方向。仅 <see cref="SortTriggerKind.ToggleClick"/> 允许翻转：同列已存在且请求方向
    /// 与当前一致时取相反方向；请求方向不同、或是显式触发、或是首次排序，都按请求方向落。
    /// </summary>
    /// <param name="currentDescending">该列当前是否降序；未排过序为 null。</param>
    /// <param name="requestedDescending">本次触发请求的方向。</param>
    /// <param name="kind">触发来源。</param>
    public static bool Resolve(bool? currentDescending, bool requestedDescending, SortTriggerKind kind)
    {
        if (kind == SortTriggerKind.ToggleClick
            && currentDescending is { } current
            && current == requestedDescending)
        {
            return !current;
        }

        return requestedDescending;
    }
}
