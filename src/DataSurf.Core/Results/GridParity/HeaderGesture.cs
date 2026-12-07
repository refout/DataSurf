namespace DataSurf.Core.Results.GridParity;

/// <summary>列头手势落到选择/排序上的意图。</summary>
public enum HeaderGestureIntent
{
    /// <summary>单击列头：选中整列并高亮，不改 ORDER BY。</summary>
    SelectColumn,

    /// <summary>Alt+单击：在现有排序上追加一条升序。</summary>
    AppendAscending,

    /// <summary>Alt+双击：在现有排序上追加一条降序。</summary>
    AppendDescending,
}

/// <summary>手势修饰键快照；与 Avalonia 输入枚举解耦，便于离线单测。</summary>
/// <param name="Alt">是否按住 Alt。</param>
/// <param name="Shift">是否按住 Shift。</param>
/// <param name="Control">是否按住 Ctrl。</param>
public readonly record struct HeaderModifiers(bool Alt, bool Shift, bool Control)
{
    /// <summary>清除排序快捷键需要 Ctrl+Alt+Shift 三键同时按住。</summary>
    public bool IsClearSortCombo => Alt && Shift && Control;
}

/// <summary>列头单击 / 双击 / 快捷键到排序意图的纯判定。</summary>
public static class HeaderGesture
{
    /// <summary>
    /// 追加列到堆叠排序的触发修饰键：alt / ctrl / shift；由设置页「添加列到排序中」写入，
    /// 默认 Alt，对应 DataGrip 默认 Alt+点击 / Alt+双击。
    /// </summary>
    public static string AppendModifier { get; set; } = "alt";

    /// <summary>
    /// 解释一次列头点击：无追加修饰键只选列；按住配置的追加修饰键时单击追加升序、双击追加降序。
    /// 普通点击绝不触发 ORDER BY。
    /// </summary>
    /// <param name="doubleClick">是否为双击。</param>
    /// <param name="modifiers">修饰键快照。</param>
    public static HeaderGestureIntent Interpret(bool doubleClick, HeaderModifiers modifiers) =>
        Interpret(doubleClick, modifiers, AppendModifier);

    /// <summary>显式指定追加修饰键的重载；离线单测可直接传值，不读静态配置。</summary>
    public static HeaderGestureIntent Interpret(bool doubleClick, HeaderModifiers modifiers, string appendModifier)
    {
        if (MatchesAppendModifier(modifiers, appendModifier))
        {
            return doubleClick ? HeaderGestureIntent.AppendDescending : HeaderGestureIntent.AppendAscending;
        }

        return HeaderGestureIntent.SelectColumn;
    }

    private static bool MatchesAppendModifier(HeaderModifiers modifiers, string appendModifier) =>
        appendModifier switch
        {
            "ctrl" => modifiers.Control,
            "shift" => modifiers.Shift,
            _ => modifiers.Alt,
        };

    /// <summary>
    /// 判定是否为清除排序快捷键：Ctrl+Alt+Shift+Backspace。
    /// </summary>
    /// <param name="modifiers">修饰键快照。</param>
    /// <param name="key">按下的键名（不区分大小写）。</param>
    public static bool IsClearSort(HeaderModifiers modifiers, string? key) =>
        modifiers.IsClearSortCombo && string.Equals(key, "Backspace", StringComparison.OrdinalIgnoreCase);
}
