using DataSurf.Core.Values;

namespace DataSurf.Core.Results.GridParity;

/// <summary>
/// 列的显示类型覆盖，取 DataGrip 2026.3「更改显示类型」子菜单的实名项。
/// 二进制列出「检测 / UUID / UUID 互换 / 文本 / 十六进制 / 十六进制和 ASCII」，
/// 数值列出「数字 / 时间戳（秒）/（毫秒）/（微秒）」；
/// 取证：grid-plugin.jar META-INF/plugin.xml `Console.TableResult.ColumnDisplayTypeChange`，
/// `ChangeColumnDisplayTypeAction.getChildren` 字节码（artifacts/_ev/javap/ChangeColumnDisplayTypeAction.txt）。
/// <see cref="Auto"/> 走列类型默认格式，即 DataGrip 的「检测」。
/// </summary>
public enum ColumnDisplayType
{
    /// <summary>检测：按列类型名与 CLR 类型走既有渲染口径。</summary>
    Auto = 0,

    /// <summary>二进制按 UUID 解释（前 16 字节，标准字节序）。</summary>
    BinaryUuid,

    /// <summary>二进制按 UUID 解释，time-low 与 time-high 互换。</summary>
    BinaryUuidSwapped,

    /// <summary>二进制按 UTF-8 文本解释，不可解码字节替换为 U+FFFD。</summary>
    BinaryText,

    /// <summary>二进制十六进制串（默认）。</summary>
    BinaryHex,

    /// <summary>二进制十六进制串 + 右侧 ASCII 栏。</summary>
    BinaryHexAscii,

    /// <summary>数值按数字显示（默认）。</summary>
    Number,

    /// <summary>整数按 Unix 时间戳（秒）解释。</summary>
    TimestampSeconds,

    /// <summary>整数按 Unix 时间戳（毫秒）解释。</summary>
    TimestampMilliseconds,

    /// <summary>整数按 Unix 时间戳（微秒）解释。</summary>
    TimestampMicroseconds,
}

/// <summary>
/// 按列形状给出适用的显示类型清单与文案键。
/// 二进制首项为「检测」并随后插分隔线（DataGrip 同构），UUID 列只出 UUID 与互换两项，
/// 数值列出四个数字解释项；其余形状只有「检测」，不摆假项。
/// </summary>
public static class DisplayTypeCatalog
{
    /// <summary>子菜单顺序；<c>null</c> 表示分隔线。</summary>
    public static IReadOnlyList<ColumnDisplayType?> Menu(ValueShape shape) => shape switch
    {
        ValueShape.Binary =>
        [
            ColumnDisplayType.Auto,
            null,
            ColumnDisplayType.BinaryUuid,
            ColumnDisplayType.BinaryUuidSwapped,
            ColumnDisplayType.BinaryText,
            ColumnDisplayType.BinaryHex,
            ColumnDisplayType.BinaryHexAscii,
        ],
        ValueShape.Uuid =>
        [
            ColumnDisplayType.Auto,
            ColumnDisplayType.BinaryUuid,
            ColumnDisplayType.BinaryUuidSwapped,
        ],
        ValueShape.Integer or ValueShape.Decimal =>
        [
            ColumnDisplayType.Auto,
            ColumnDisplayType.TimestampSeconds,
            ColumnDisplayType.TimestampMilliseconds,
            ColumnDisplayType.TimestampMicroseconds,
        ],
        _ => [ColumnDisplayType.Auto],
    };

    /// <summary>某形状下可选的具体类型（已剔除分隔线），顺序即菜单顺序。</summary>
    public static IReadOnlyList<ColumnDisplayType> Applicable(ValueShape shape) =>
        [.. Menu(shape).OfType<ColumnDisplayType>()];

    /// <summary>某形状的默认显示类型；未覆盖形状回退 <see cref="ColumnDisplayType.Auto"/>。</summary>
    public static ColumnDisplayType DefaultFor(ValueShape shape) => shape switch
    {
        ValueShape.Binary => ColumnDisplayType.BinaryHex,
        ValueShape.Uuid => ColumnDisplayType.BinaryUuid,
        _ => ColumnDisplayType.Auto,
    };

    /// <summary>显示类型对应的本地化文案资源键。</summary>
    public static string HeaderKey(ColumnDisplayType type) => type switch
    {
        ColumnDisplayType.BinaryUuid => "Grid Display Type Uuid",
        ColumnDisplayType.BinaryUuidSwapped => "Grid Display Type Uuid Swapped",
        ColumnDisplayType.BinaryText => "Grid Display Type Text",
        ColumnDisplayType.BinaryHex => "Grid Display Type Binary Hex",
        ColumnDisplayType.BinaryHexAscii => "Grid Display Type Binary Hex Ascii",
        ColumnDisplayType.Number => "Grid Display Type Number",
        ColumnDisplayType.TimestampSeconds => "Grid Display Type Timestamp Seconds",
        ColumnDisplayType.TimestampMilliseconds => "Grid Display Type Timestamp Milliseconds",
        ColumnDisplayType.TimestampMicroseconds => "Grid Display Type Timestamp Microseconds",
        _ => "Grid Display Type Auto",
    };
}

/// <summary>
/// 本地筛选器变体，与 DataGrip 列头本地筛选浮层的三类入口同构：
/// 取值列表（等于）、文本包含、条件编辑。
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
