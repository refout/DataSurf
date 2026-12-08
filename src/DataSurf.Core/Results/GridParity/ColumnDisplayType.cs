using DataSurf.Core.Values;

namespace DataSurf.Core.Results.GridParity;

/// <summary>
/// 列的显示类型覆盖。<see cref="Auto"/> 走列类型默认格式；其余枚举只收录我方渲染链
/// 真实能产出的格式，未实现的解释类型（如 JSON 重排、日期时间另解）不在此列，避免假支持。
/// </summary>
public enum ColumnDisplayType
{
    /// <summary>默认格式：按列类型名与 CLR 类型走既有渲染口径。</summary>
    Auto = 0,

    /// <summary>二进制：十六进制（默认）。</summary>
    BinaryHex,

    /// <summary>二进制：Base64。</summary>
    BinaryBase64,

    /// <summary>UUID：标准 GUID 串（默认）。</summary>
    UuidStandard,

    /// <summary>UUID：无连字符的 32 位数字串。</summary>
    UuidDigits,

    /// <summary>UUID：大写形式。</summary>
    UuidUpper,
}

/// <summary>
/// 按列形状给出适用的显示类型清单与文案键；桌面列头子菜单据此逐项出项，
/// 不适用的格式不出现，也不置灰占位。
/// </summary>
public static class DisplayTypeCatalog
{
    /// <summary>某形状下可选的显示类型，顺序即菜单顺序；首项为该形状默认。</summary>
    public static IReadOnlyList<ColumnDisplayType> Applicable(ValueShape shape) => shape switch
    {
        ValueShape.Binary => [ColumnDisplayType.BinaryHex, ColumnDisplayType.BinaryBase64],
        ValueShape.Uuid =>
            [ColumnDisplayType.UuidStandard, ColumnDisplayType.UuidDigits, ColumnDisplayType.UuidUpper],
        _ => [ColumnDisplayType.Auto],
    };

    /// <summary>某形状的默认显示类型；未覆盖形状回退 <see cref="ColumnDisplayType.Auto"/>。</summary>
    public static ColumnDisplayType DefaultFor(ValueShape shape) => shape switch
    {
        ValueShape.Binary => ColumnDisplayType.BinaryHex,
        ValueShape.Uuid => ColumnDisplayType.UuidStandard,
        _ => ColumnDisplayType.Auto,
    };

    /// <summary>显示类型对应的本地化文案资源键。</summary>
    public static string HeaderKey(ColumnDisplayType type) => type switch
    {
        ColumnDisplayType.BinaryHex => "Grid Display Type Binary Hex",
        ColumnDisplayType.BinaryBase64 => "Grid Display Type Binary Base64",
        ColumnDisplayType.UuidStandard => "Grid Display Type Uuid Standard",
        ColumnDisplayType.UuidDigits => "Grid Display Type Uuid Digits",
        ColumnDisplayType.UuidUpper => "Grid Display Type Uuid Upper",
        _ => "Grid Display Type Auto",
    };
}

/// <summary>
/// 本地筛选器变体。<see cref="Equals"/> 走取值精确匹配，<see cref="Contains"/> 走子串包含，
/// <see cref="Custom"/> 打开条件编辑对话框，确认后走既有下推 / 本地包含回退链路。
/// </summary>
public enum ColumnFilterMode
{
    /// <summary>等于：取值列表精确匹配（既有取值筛选链）。</summary>
    Equals = 0,

    /// <summary>包含：子串忽略大小写匹配（既有列条件链）。</summary>
    Contains,

    /// <summary>自定义：条件编辑对话框，选用既有完整运算符集合。</summary>
    Custom,
}

/// <summary>本地筛选器变体的文案与顺序口径。</summary>
public static class FilterModeCatalog
{
    /// <summary>可选变体，顺序即浮层内顺序。</summary>
    public static IReadOnlyList<ColumnFilterMode> Modes { get; } =
    [
        ColumnFilterMode.Equals,
        ColumnFilterMode.Contains,
        ColumnFilterMode.Custom,
    ];

    /// <summary>变体对应的本地化文案资源键。</summary>
    public static string HeaderKey(ColumnFilterMode mode) => mode switch
    {
        ColumnFilterMode.Contains => "Grid Filter Mode Contains",
        ColumnFilterMode.Custom => "Grid Filter Mode Custom",
        _ => "Grid Filter Mode Equals",
    };
}
