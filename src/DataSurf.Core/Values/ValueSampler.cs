using DataSurf.Abstractions;

namespace DataSurf.Core.Values;

/// <summary>
/// 把统计采样里的取值降到可暴露给智能体的粒度：
/// 文本只给前缀与长度，数值/时间只给范围，二进制与凭据类列不给任何值。
/// </summary>
public static class ValueSampler
{
    private static readonly string[] CredentialMarkers =
    {
        "password", "passwd", "pwd", "secret", "token", "apikey", "api_key",
        "private_key", "privatekey", "credential", "auth_token", "session_key",
    };

    private const int PrefixLength = 8;

    /// <summary>按列名判断是否为凭据类列；这类列的取值不对外暴露。</summary>
    /// <param name="name">列名。</param>
    /// <returns>命中凭据类关键字时为 true。</returns>
    public static bool IsCredentialColumn(string name)
    {
        var normalized = name.ToLowerInvariant();
        foreach (var marker in CredentialMarkers)
        {
            if (normalized.Contains(marker, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>按列类型判断是否为二进制列。</summary>
    /// <param name="dataType">数据库列类型名。</param>
    /// <returns>二进制类型为 true。</returns>
    public static bool IsBinaryType(string dataType)
    {
        var type = BaseType(dataType);
        return type is "bytea" or "blob" or "binary" or "varbinary" or "image" or "bit";
    }

    /// <summary>按列类型判断是否为数值列。</summary>
    /// <param name="dataType">数据库列类型名。</param>
    /// <returns>数值类型为 true。</returns>
    public static bool IsNumericType(string dataType)
    {
        var type = BaseType(dataType);
        return type is "smallint" or "integer" or "int" or "int2" or "int4" or "int8" or "bigint"
            or "numeric" or "decimal" or "real" or "double precision" or "float" or "float4"
            or "float8" or "money" or "serial" or "bigserial" or "number";
    }

    /// <summary>按列类型判断是否为日期时间列。</summary>
    /// <param name="dataType">数据库列类型名。</param>
    /// <returns>日期时间类型为 true。</returns>
    public static bool IsTemporalType(string dataType)
    {
        var type = BaseType(dataType);
        return type.StartsWith("timestamp", StringComparison.Ordinal)
            || type.StartsWith("date", StringComparison.Ordinal)
            || type.StartsWith("time", StringComparison.Ordinal);
    }

    /// <summary>按列类型判断是否为文本或类文本列。</summary>
    /// <param name="dataType">数据库列类型名。</param>
    /// <returns>文本类类型为 true。</returns>
    public static bool IsTextType(string dataType)
    {
        var type = BaseType(dataType);
        return type.Contains("char", StringComparison.Ordinal)
            || type.Contains("text", StringComparison.Ordinal)
            || type is "uuid" or "name" or "citext" or "enum";
    }

    /// <summary>按列名与类型改写一条采样；返回的实例可以直接交给智能体。</summary>
    public static ColumnSample Apply(ColumnSample sample)
    {
        if (IsCredentialColumn(sample.Name))
        {
            return sample with { TopValues = Array.Empty<string>(), RangeLow = null, RangeHigh = null };
        }

        if (IsBinaryType(sample.DataType))
        {
            return sample with { TopValues = Array.Empty<string>(), RangeLow = null, RangeHigh = null };
        }

        if (IsNumericType(sample.DataType) || IsTemporalType(sample.DataType))
        {
            return sample with { TopValues = Array.Empty<string>() };
        }

        // 文本只留前缀，范围边界本身就是取值，整段丢掉
        if (IsTextType(sample.DataType))
        {
            return sample with
            {
                RangeLow = null,
                RangeHigh = null,
                TopValues = sample.TopValues
                    .Where(value => value is not null)
                    .Select(value => Prefix(value!))
                    .Take(5)
                    .ToArray(),
            };
        }

        var masked = sample.TopValues
            .Where(value => value is not null)
            .Select(value => Prefix(value!))
            .Take(5)
            .ToArray();

        return sample with { TopValues = masked };
    }

    /// <summary>只保留前缀字符与总长度，避免把整段文本带出去。</summary>
    public static string Prefix(string value)
    {
        if (value.Length <= PrefixLength)
        {
            return value + "（" + value.Length + " 字）";
        }

        return value[..PrefixLength] + "…（共 " + value.Length + " 字）";
    }

    private static string BaseType(string dataType)
    {
        var type = dataType.Trim().ToLowerInvariant();
        var paren = type.IndexOf('(');
        if (paren > 0)
        {
            type = type[..paren].Trim();
        }

        var space = type.IndexOf(' ');
        if (space > 0 && type.StartsWith("double", StringComparison.Ordinal) is false)
        {
            type = type[..space];
        }

        return type;
    }
}
