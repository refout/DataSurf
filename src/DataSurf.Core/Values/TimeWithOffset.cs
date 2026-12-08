using System.Globalization;

namespace DataSurf.Core.Values;

/// <summary>
/// 带固定偏移的纯时间：对应 PG <c>timetz</c>（time with time zone）这类只有墙钟时间与偏移、
/// 没有日期分量的列。.NET BCL 没有同等类型，Npgsql 把 timetz 投影成日期落在 BCL 纪元的
/// <see cref="DateTimeOffset"/>；本结构只保留时间部分与原始偏移，丢弃日期伪分量。
/// 值只读；展示格式化不二次换算时区，也不回写驱动原始值。
/// </summary>
/// <param name="Time">列里的本地墙钟时间，不含日期。</param>
/// <param name="Offset">相对 UTC 的原始偏移，符号保留；不随显示时区设置改写。</param>
public readonly record struct TimeWithOffset(TimeOnly Time, TimeSpan Offset) : IFormattable
{
    /// <inheritdoc />
    public string ToString(string? format, IFormatProvider? provider)
    {
        var pattern = string.IsNullOrWhiteSpace(format) ? "HH:mm:ss" : format;
        var kind = OffsetPattern.Detect(pattern);
        var prefix = OffsetPattern.PrefixBeforeToken(pattern, kind);
        var timePattern = string.IsNullOrWhiteSpace(prefix) ? "HH:mm:ss" : prefix;

        var timeText = Time.ToString(timePattern, provider ?? CultureInfo.InvariantCulture);
        return kind == OffsetTokenKind.None ? timeText : timeText + FormatOffset(Offset, kind);
    }

    /// <summary>
    /// 从驱动投影的 <see cref="DateTimeOffset"/> 取时间部分与原始偏移；日期伪分量（Npgsql timetz 落在 BCL 纪元）丢弃。
    /// </summary>
    /// <param name="offset">provider 读到的原始值。</param>
    /// <returns>保留墙钟时间与偏移的承载实例。</returns>
    public static TimeWithOffset FromDateTimeOffset(DateTimeOffset offset) =>
        new(TimeOnly.FromTimeSpan(offset.TimeOfDay), offset.Offset);

    /// <summary>
    /// 把偏移按指定占位口径格式化：Java/DataGrip Z 输出 <c>+hhmm</c> 无冒号；遗留 .NET z 系列输出 <c>+hh:mm</c> 带冒号。
    /// SQL 偏移只到分钟，秒分量不出现。
    /// </summary>
    /// <param name="offset">相对 UTC 的偏移。</param>
    /// <param name="kind">模式串里识别出的偏移占位口径。</param>
    /// <returns>带符号的偏移文本。</returns>
    internal static string FormatOffset(TimeSpan offset, OffsetTokenKind kind)
    {
        var colon = kind == OffsetTokenKind.NetColon;
        var sign = offset < TimeSpan.Zero ? "-" : "+";
        var abs = offset.Duration();
        return string.Format(
            CultureInfo.InvariantCulture,
            colon ? "{0}{1:00}:{2:00}" : "{0}{1:00}{2:00}",
            sign,
            abs.Hours,
            abs.Minutes);
    }
}
