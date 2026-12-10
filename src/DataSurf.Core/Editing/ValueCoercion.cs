using System.Globalization;
using DataSurf.Abstractions;

namespace DataSurf.Core.Editing;

/// <summary>
/// 把外部输入（命令行文本、JSON 字符串）按列的数据库类型转成驱动能绑定的值。
/// 只做确定的转换：认不出的类型原样传下去，让数据库自己报错，不猜。
/// </summary>
public static class ValueCoercion
{
    /// <summary>
    /// 把外部输入按列类型转成驱动可绑定的值；字符串 <c>null</c> 转为 SQL NULL，认不出的类型原样下传交由数据库报错。
    /// </summary>
    /// <param name="value">待转换的输入值。</param>
    /// <param name="column">目标列元数据，提供类型名。</param>
    /// <returns>转换后可绑定的值；无法确定转换时返回原字符串。</returns>
    /// <exception cref="ProviderException">布尔列收到无法识别的取值。</exception>
    public static object? Coerce(object? value, ColumnInfo column)
    {
        if (value is not string text)
        {
            return value;
        }

        if (string.Equals(text, "null", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var type = column.TypeName.ToLowerInvariant();
        if (short.TryParse(text, CultureInfo.InvariantCulture, out var shortValue) && type is "int2" or "smallint")
        {
            return shortValue;
        }

        if (int.TryParse(text, CultureInfo.InvariantCulture, out var intValue) && type is "int4" or "integer" or "int" or "serial")
        {
            return intValue;
        }

        if (long.TryParse(text, CultureInfo.InvariantCulture, out var longValue) && type is "int8" or "bigint" or "bigserial")
        {
            return longValue;
        }

        if (decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var decimalValue)
            && type is "numeric" or "decimal" or "money")
        {
            return decimalValue;
        }

        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var doubleValue)
            && type is "float4" or "real" or "float8" or "double precision")
        {
            return doubleValue;
        }

        if (type is "bool" or "boolean")
        {
            return text.ToLowerInvariant() switch
            {
                "true" or "t" or "1" or "yes" => true,
                "false" or "f" or "0" or "no" => false,
                _ => throw new ProviderException(ProviderErrorKind.Unknown, "不是合法的布尔值：" + text),
            };
        }

        if (type == "uuid" && Guid.TryParse(text, out var guid))
        {
            return guid;
        }

        // 日期与时间保持字符串由数据库解析：值可能带时区或只到分钟，交给驱动判断更可靠
        return text;
    }
}
