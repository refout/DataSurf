namespace DataSurf.Core.Values;

/// <summary>
/// 单独成列的时区偏移标识（如 <c>+08:00</c>），不绑定任何日期时间值。
/// 用于列只表达偏移、结果值不含墙钟时间的口径；值只读，不参与就地文本编辑往返。
/// </summary>
/// <param name="Offset">相对 UTC 的原始偏移，符号保留。</param>
public readonly record struct ZoneOffset(TimeSpan Offset) : IFormattable
{
    /// <inheritdoc />
    public string ToString(string? format, IFormatProvider? provider) =>
        TimeWithOffset.ZoneOffsetText(Offset);
}
