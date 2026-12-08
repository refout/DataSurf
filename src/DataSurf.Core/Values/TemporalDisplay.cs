using System.Globalization;

namespace DataSurf.Core.Values;

/// <summary>
/// 自定义日期 / 时间显示格式模式集合，对应 DataGrip 设置页「Custom Date/Time Formats」六类格式项；
/// 空模式由 <see cref="TemporalDisplay"/> 退回默认口径。
/// </summary>
public sealed record TemporalFormats(
    string DateTime,
    string DateTimeWithZone,
    string Time,
    string TimeWithZone,
    string Date,
    string TimeZone)
{
    /// <summary>
    /// 默认模式对齐 DataGrip 2026.3 实拍口径：带偏移占位用大写 Z，渲染无冒号偏移（+0800 / -0500），
    /// 与设置页显示串、实时预览、网格渲染三处一致。
    /// </summary>
    public static TemporalFormats Default { get; } = new(
        "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-dd HH:mm:ss Z",
        "HH:mm:ss",
        "HH:mm:ss Z",
        "yyyy-MM-dd",
        "Z");
}

/// <summary>
/// 偏移占位口径：DataGrip（Java <c>DateTimeFormatter</c>）大写 <c>Z</c> 输出无冒号 RFC822 偏移 <c>+0800</c>；
/// 遗留 .NET <c>z</c>/<c>zz</c>/<c>zzz</c> 输出带冒号 <c>+08:00</c>。
/// </summary>
internal enum OffsetTokenKind
{
    /// <summary>模式串里没有偏移占位，只渲染墙钟时间 / 日期部分。</summary>
    None,

    /// <summary>Java/DataGrip 口径 Z：偏移输出 +hhmm，无冒号。</summary>
    JavaNoColon,

    /// <summary>遗留 .NET 口径 z/zz/zzz：偏移输出 +hh:mm，保留旧行为，避免老配置或手改 .NET 写法崩。</summary>
    NetColon,
}

/// <summary>偏移占位识别与模式串拆分；识别顺序先 .NET z 系列再 Java Z，避免把 zzz 误判成字面 Z。</summary>
internal static class OffsetPattern
{
    /// <summary>识别模式串里的偏移占位口径；空串按无占位处理。</summary>
    public static OffsetTokenKind Detect(string? pattern)
    {
        if (string.IsNullOrEmpty(pattern))
        {
            return OffsetTokenKind.None;
        }

        if (pattern.Contains("zzz", StringComparison.Ordinal)
            || pattern.Contains("zz", StringComparison.Ordinal)
            || pattern.Contains('z'))
        {
            return OffsetTokenKind.NetColon;
        }

        return pattern.Contains('Z') ? OffsetTokenKind.JavaNoColon : OffsetTokenKind.None;
    }

    /// <summary>取偏移占位之前的前缀部分；无占位时返回原模式串。</summary>
    public static string PrefixBeforeToken(string pattern, OffsetTokenKind kind)
    {
        var index = kind switch
        {
            OffsetTokenKind.NetColon => pattern.IndexOfAny(new[] { 'z' }),
            OffsetTokenKind.JavaNoColon => pattern.IndexOf('Z'),
            _ => -1,
        };
        return index < 0 ? pattern : pattern[..index];
    }
}

/// <summary>按值类型把日期时间值格式化成展示文本；格式串为空或非法时退回默认模式。</summary>
public static class TemporalDisplay
{
    /// <summary>
    /// 把日期时间值按对应格式模式格式化；非时间类型原样转文本。
    /// 带偏移的纯时间走 <see cref="TimeWithOffset"/>，单独偏移标识走 <see cref="ZoneOffset"/>；
    /// 带偏移的值只按原始偏移展示，不在这里二次换算时区。
    /// </summary>
    public static string Format(object? value, TemporalFormats formats)
    {
        ArgumentNullException.ThrowIfNull(formats);
        return value switch
        {
            DateTime dateTime => Format(dateTime, formats.DateTime, TemporalFormats.Default.DateTime),
            DateTimeOffset offset => FormatOffsetValue(offset, offset.Offset, formats.DateTimeWithZone, TemporalFormats.Default.DateTimeWithZone),
            DateOnly date => Format(date, formats.Date, TemporalFormats.Default.Date),
            TimeOnly time => Format(time, formats.Time, TemporalFormats.Default.Time),
            TimeWithOffset withOffset => FormatOffsetValue(withOffset, withOffset.Offset, formats.TimeWithZone, TemporalFormats.Default.TimeWithZone),
            ZoneOffset zone => Format(zone, formats.TimeZone, TemporalFormats.Default.TimeZone),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty,
        };
    }

    private static string Format<T>(T value, string? pattern, string fallback) where T : IFormattable
    {
        if (!string.IsNullOrWhiteSpace(pattern))
        {
            try
            {
                return value.ToString(pattern, CultureInfo.InvariantCulture);
            }
            catch (FormatException)
            {
                // 自定义模式非法时退回默认模式，不让单元格显示报错文本。
            }
        }

        return value.ToString(fallback, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// 带偏移的值：先按偏移占位口径把模式串拆成「时间 / 日期前缀 + 偏移占位」，前缀交给值自身渲染，
    /// 偏移按原始偏移文本追加；显示时区设置不在这里二次换算，也不改写底层值。
    /// </summary>
    private static string FormatOffsetValue<T>(T value, TimeSpan offset, string? pattern, string fallback)
        where T : IFormattable
    {
        var resolved = string.IsNullOrWhiteSpace(pattern) ? fallback : pattern!;
        try
        {
            return RenderOffsetValue(value, offset, resolved);
        }
        catch (FormatException)
        {
            // 自定义模式非法时退回默认模式，不让单元格显示报错文本。
            return RenderOffsetValue(value, offset, fallback);
        }
    }

    private static string RenderOffsetValue<T>(T value, TimeSpan offset, string pattern) where T : IFormattable
    {
        var kind = OffsetPattern.Detect(pattern);
        var prefix = OffsetPattern.PrefixBeforeToken(pattern, kind);
        var baseText = string.IsNullOrWhiteSpace(prefix)
            ? value.ToString(null, CultureInfo.InvariantCulture)
            : value.ToString(prefix, CultureInfo.InvariantCulture);

        return kind == OffsetTokenKind.None
            ? baseText
            : baseText + TimeWithOffset.FormatOffset(offset, kind);
    }
}
