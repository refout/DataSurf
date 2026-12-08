namespace DataSurf.Core.Values;

/// <summary>布尔单元格快捷置值的目标状态。</summary>
public enum BooleanQuickTarget
{
    /// <summary>置 true。</summary>
    True,

    /// <summary>置 false。</summary>
    False,

    /// <summary>置 SQL NULL。</summary>
    Null,

    /// <summary>置列默认值。</summary>
    Default,

    /// <summary>generated / computed 标识：对应 g / c 两个字母；是否有语义取决于列元数据里的生成列状态，按下不改值。</summary>
    Unsupported,
}

/// <summary>Space 轮转所处的布尔三态。</summary>
public enum BooleanCycleState
{
    /// <summary>true。</summary>
    True,

    /// <summary>false。</summary>
    False,

    /// <summary>SQL NULL。</summary>
    Null,
}

/// <summary>
/// 布尔单元格的快捷输入规则：首字母置值与 Space 三态轮转。
/// 字母口径来自 DataGrip 2026.2「Data Editor and Viewer」布尔编辑说明：
/// f=false、t=true、d=default、n=null、g=generated、c=computed。
/// g / c 只承载生成/计算列标识语义，是否提示生成列取决于列元数据，本身不写值。
/// </summary>
public static class BooleanInputRules
{
    /// <summary>把键入首字母映射成快捷置值目标；不是布尔快捷字母时返回 null。</summary>
    /// <param name="letter">键入字符，大小写不敏感。</param>
    /// <returns>对应的置值目标；未识别字母返回 null。</returns>
    public static BooleanQuickTarget? ResolveLetter(char letter) =>
        char.ToLowerInvariant(letter) switch
        {
            'f' => BooleanQuickTarget.False,
            't' => BooleanQuickTarget.True,
            'd' => BooleanQuickTarget.Default,
            'n' => BooleanQuickTarget.Null,
            'g' => BooleanQuickTarget.Unsupported,
            'c' => BooleanQuickTarget.Unsupported,
            _ => null,
        };

    /// <summary>识别当前单元格值所处的布尔三态；不是可识别布尔值时返回 null。</summary>
    /// <param name="value">单元格当前值（含待提交改动）。</param>
    /// <returns>识别出的三态；无法识别返回 null。</returns>
    public static BooleanCycleState? StateOf(object? value)
    {
        if (value is null || value is DBNull)
        {
            return BooleanCycleState.Null;
        }

        if (value is bool flag)
        {
            return flag ? BooleanCycleState.True : BooleanCycleState.False;
        }

        if (value is string text)
        {
            if (text.Equals("true", StringComparison.OrdinalIgnoreCase))
            {
                return BooleanCycleState.True;
            }

            if (text.Equals("false", StringComparison.OrdinalIgnoreCase))
            {
                return BooleanCycleState.False;
            }
        }

        return null;
    }

    /// <summary>
    /// Space 轮转：true → false → null → true，顺序对齐下拉列项 true / false / NULL。
    /// </summary>
    /// <param name="current">当前三态。</param>
    /// <returns>轮转后的三态。</returns>
    public static BooleanCycleState CycleNext(BooleanCycleState current) =>
        current switch
        {
            BooleanCycleState.True => BooleanCycleState.False,
            BooleanCycleState.False => BooleanCycleState.Null,
            _ => BooleanCycleState.True,
        };
}
