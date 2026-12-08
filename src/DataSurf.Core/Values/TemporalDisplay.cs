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
    /// <summary>默认模式与改造前网格硬编码口径一致。</summary>
    public static TemporalFormats Default { get; } = new(
        "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-dd HH:mm:ss",
        "HH:mm:ss",
        "HH:mm:sszzz",
        "yyyy-MM-dd",
        "zzz");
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
            DateTimeOffset offset => Format(offset, formats.DateTimeWithZone, TemporalFormats.Default.DateTimeWithZone),
            DateOnly date => Format(date, formats.Date, TemporalFormats.Default.Date),
            TimeOnly time => Format(time, formats.Time, TemporalFormats.Default.Time),
            TimeWithOffset withOffset => Format(withOffset, formats.TimeWithZone, TemporalFormats.Default.TimeWithZone),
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
}
