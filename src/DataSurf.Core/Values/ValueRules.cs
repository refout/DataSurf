using System.Globalization;

namespace DataSurf.Core.Values;

/// <summary>列的输入形状，决定客户端编辑框做哪种格式校验。</summary>
public enum ValueShape
{
    /// <summary>文本类列。</summary>
    Text,

    /// <summary>布尔列。</summary>
    Boolean,

    /// <summary>整数列。</summary>
    Integer,

    /// <summary>定点或浮点数值列。</summary>
    Decimal,

    /// <summary>只带日期的列。</summary>
    Date,

    /// <summary>不带时区的日期时间列。</summary>
    Timestamp,

    /// <summary>带时区的时间戳列。</summary>
    TimestampWithZone,

    /// <summary>带固定偏移的纯时间列（PG timetz）；偏移与墙钟时间不可分，不内联编辑。</summary>
    TimeWithZone,

    /// <summary>通用唯一标识符列。</summary>
    Uuid,

    /// <summary>JSON 文档列。</summary>
    Json,

    /// <summary>二进制大对象列。</summary>
    Binary,

    /// <summary>类型名无法判断形状。</summary>
    Unknown,
}

/// <summary>
/// 按列类型名判断输入形状。只做客户端能确定的校验（能不能解析成这个形状），
/// 长度、精度、枚举合法性一律交给服务端，客户端不改写也不截断用户的输入。
/// </summary>
public static class ValueRules
{
    /// <summary>按列类型名判断输入形状；类型名无法识别时返回 <see cref="ValueShape.Unknown"/>。</summary>
    /// <param name="typeName">数据库列类型名，大小写不敏感。</param>
    /// <returns>对应的输入形状。</returns>
    public static ValueShape Classify(string? typeName)
    {
        var type = (typeName ?? string.Empty).ToLowerInvariant();
        if (type.Length == 0)
        {
            return ValueShape.Unknown;
        }

        if (type.Contains("bool", StringComparison.Ordinal))
        {
            return ValueShape.Boolean;
        }

        if (type.Contains("json", StringComparison.Ordinal))
        {
            return ValueShape.Json;
        }

        if (type.Contains("uuid", StringComparison.Ordinal))
        {
            return ValueShape.Uuid;
        }

        if (type.Contains("bytea", StringComparison.Ordinal) || type.Contains("blob", StringComparison.Ordinal)
            || type.Contains("binary", StringComparison.Ordinal))
        {
            return ValueShape.Binary;
        }

        // timetz 先于 timestamp 判定：两者都含 time/with time zone 字样，纯时间不带日期分量。
        if (type.Contains("timetz", StringComparison.Ordinal)
            || type.Contains("time with time zone", StringComparison.Ordinal))
        {
            return ValueShape.TimeWithZone;
        }

        if (type.Contains("timestamptz", StringComparison.Ordinal) || type.Contains("with time zone", StringComparison.Ordinal))
        {
            return ValueShape.TimestampWithZone;
        }

        if (type.Contains("timestamp", StringComparison.Ordinal) || type.Contains("datetime", StringComparison.Ordinal))
        {
            return ValueShape.Timestamp;
        }

        if (type.Contains("date", StringComparison.Ordinal))
        {
            return ValueShape.Date;
        }

        if (type.Contains("int", StringComparison.Ordinal) || type.Contains("serial", StringComparison.Ordinal))
        {
            return ValueShape.Integer;
        }

        if (type.Contains("numeric", StringComparison.Ordinal) || type.Contains("decimal", StringComparison.Ordinal)
            || type.Contains("double", StringComparison.Ordinal) || type.Contains("real", StringComparison.Ordinal)
            || type.Contains("float", StringComparison.Ordinal) || type.Contains("money", StringComparison.Ordinal))
        {
            return ValueShape.Decimal;
        }

        if (type.Contains("time", StringComparison.Ordinal))
        {
            return ValueShape.Timestamp;
        }

        if (type.Contains("char", StringComparison.Ordinal) || type.Contains("text", StringComparison.Ordinal)
            || type.Contains("string", StringComparison.Ordinal) || type.Contains("varchar", StringComparison.Ordinal))
        {
            return ValueShape.Text;
        }

        return ValueShape.Unknown;
    }

    /// <summary>给出该形状在编辑框里可填的示例文本。</summary>
    /// <param name="shape">列的输入形状。</param>
    /// <returns>面向用户的示例字符串。</returns>
    public static string Example(ValueShape shape) => shape switch
    {
        ValueShape.Boolean => "true / false / NULL",
        ValueShape.Integer => "整数，例如 42",
        ValueShape.Decimal => "数字，例如 12.5",
        ValueShape.Date => "yyyy-MM-dd，例如 2026-01-31",
        ValueShape.Timestamp => "yyyy-MM-dd HH:mm:ss，例如 2026-01-31 09:30:00",
        ValueShape.TimestampWithZone => "带时区的时间戳，例如 2026-01-31 09:30:00+08:00",
        ValueShape.TimeWithZone => "带偏移的纯时间，例如 09:30:00+08:00；不支持就地编辑",
        ValueShape.Uuid => "32 位 UUID，例如 0f8fad5b-d9cb-469f-a165-70867728950e",
        ValueShape.Json => "合法 JSON，例如 {\"a\":1}",
        ValueShape.Binary => "二进制列不能内联编辑，只能整体替换",
        _ => "文本",
    };

    /// <summary>返回 null 表示形状可以接受；NULL 字样永远合法。</summary>
    public static string? Validate(string? typeName, string? text)
    {
        if (text is null || text.Equals("NULL", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var shape = Classify(typeName);
        var ok = shape switch
        {
            ValueShape.Boolean => text is "true" or "false" or "0" or "1"
                || bool.TryParse(text, out _),
            ValueShape.Integer => long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out _),
            ValueShape.Decimal => decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out _),
            ValueShape.Date => DateOnly.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
            ValueShape.Timestamp => DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
            ValueShape.TimestampWithZone => DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
            // 纯时间与偏移必须一起往返；文本框拆不出原始偏移，一律不接受内联录入。
            ValueShape.TimeWithZone => false,
            ValueShape.Uuid => Guid.TryParse(text, out _),
            ValueShape.Json => LooksLikeJson(text),
            ValueShape.Binary => false,
            _ => true,
        };

        if (ok)
        {
            return null;
        }

        return "格式不符，示例：" + Example(shape);
    }

    /// <summary>JSON 只查首尾和明显截断，合法性与语义交给服务端。</summary>
    private static bool LooksLikeJson(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.Length < 2)
        {
            return false;
        }

        var open = trimmed[0];
        var close = trimmed[^1];
        return (open == '{' && close == '}') || (open == '[' && close == ']');
    }
}
