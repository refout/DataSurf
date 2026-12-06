using System.Globalization;
using System.Text;
using DataSurf.Abstractions;

namespace DataSurf.Core.Sql;

/// <summary>生成字面量与标识符引用的方言；只有引用方式与时间/二进制的写法不同。</summary>
public enum SqlDialect
{
    Postgres,
    Sqlite,
    MySql,
    SqlServer,
}

/// <summary>
/// 把结果集里的行还原成 INSERT / UPDATE 文本。
/// 值按类型写成字面量；标识符按方言引用：PG/SQLite 双引号、MySQL 反引号、SQL Server 方括号。
/// </summary>
public static class CopyAsSql
{
    /// <summary>按 provider id 解析方言；未知退回 PostgreSQL 口径。</summary>
    public static SqlDialect FromProviderId(string? providerId) =>
        (providerId ?? string.Empty).ToLowerInvariant() switch
        {
            "sqlite" => SqlDialect.Sqlite,
            "mysql" or "mariadb" => SqlDialect.MySql,
            "sqlserver" or "mssql" => SqlDialect.SqlServer,
            _ => SqlDialect.Postgres,
        };

    /// <summary>多行 INSERT；columns 为空表示全部列。</summary>
    public static IReadOnlyList<string> InsertMany(
        string? schema,
        string table,
        QueryResult result,
        IEnumerable<int> rows,
        IReadOnlyList<int>? columns,
        SqlDialect dialect = SqlDialect.Postgres)
    {
        var indexes = columns is { Count: > 0 }
            ? columns.ToArray()
            : Enumerable.Range(0, result.Columns.Count).ToArray();
        var names = indexes.Select(index => Quote(result.Columns[index].Name, dialect));
        var head = "insert into " + Qualified(schema, table, dialect) + " (" + string.Join(", ", names) + ") values (";
        var statements = new List<string>();
        foreach (var rowIndex in rows)
        {
            var row = Row(result, rowIndex);
            var values = indexes.Select(index => Literal(row[index], dialect));
            statements.Add(head + string.Join(", ", values) + ");");
        }

        return statements;
    }

    /// <summary>按主键生成 UPDATE；没有键列时返回 null，由调用方说明原因。</summary>
    public static IReadOnlyList<string>? UpdateMany(
        string? schema,
        string table,
        QueryResult result,
        IEnumerable<int> rows,
        IReadOnlyCollection<string> keyColumns,
        IReadOnlyList<int>? columns = null,
        SqlDialect dialect = SqlDialect.Postgres)
    {
        var keys = Enumerable.Range(0, result.Columns.Count)
            .Where(index => keyColumns.Contains(result.Columns[index].Name, StringComparer.OrdinalIgnoreCase))
            .ToArray();
        if (keys.Length == 0)
        {
            return null;
        }

        var targets = columns is { Count: > 0 }
            ? columns.Where(index => !keys.Contains(index)).ToArray()
            : Enumerable.Range(0, result.Columns.Count).Except(keys).ToArray();

        var statements = new List<string>();
        foreach (var rowIndex in rows)
        {
            var row = Row(result, rowIndex);
            var set = targets.Select(index => Quote(result.Columns[index].Name, dialect) + " = " + Literal(row[index], dialect));
            var where = keys.Select(index => Quote(result.Columns[index].Name, dialect) + " = " + Literal(row[index], dialect));
            statements.Add("update " + Qualified(schema, table, dialect)
                           + " set " + string.Join(", ", set)
                           + " where " + string.Join(" and ", where) + ";");
        }

        return statements;
    }

    /// <summary>按主键生成 DELETE；没有键列时返回 null。</summary>
    public static IReadOnlyList<string>? DeleteMany(
        string? schema,
        string table,
        QueryResult result,
        IEnumerable<int> rows,
        IReadOnlyCollection<string> keyColumns,
        SqlDialect dialect = SqlDialect.Postgres)
    {
        var keys = Enumerable.Range(0, result.Columns.Count)
            .Where(index => keyColumns.Contains(result.Columns[index].Name, StringComparer.OrdinalIgnoreCase))
            .ToArray();
        if (keys.Length == 0)
        {
            return null;
        }

        var statements = new List<string>();
        foreach (var rowIndex in rows)
        {
            var row = Row(result, rowIndex);
            var where = keys.Select(index => Quote(result.Columns[index].Name, dialect) + " = " + Literal(row[index], dialect));
            statements.Add("delete from " + Qualified(schema, table, dialect)
                           + " where " + string.Join(" and ", where) + ";");
        }

        return statements;
    }

    public static string Insert(string? schema, string table, QueryResult result, int rowIndex)
    {
        var row = Row(result, rowIndex);
        var columns = result.Columns.Select(static c => Quote(c.Name));
        var values = new List<string>(row.Length);
        for (var i = 0; i < row.Length; i++)
        {
            values.Add(Literal(row[i]));
        }

        return "insert into " + Qualified(schema, table)
            + " (" + string.Join(", ", columns) + ")"
            + " values (" + string.Join(", ", values) + ");";
    }

    /// <summary>SET 只写非键列，键列进 WHERE；没有键列时退化成整行等于，调用方负责确认。</summary>
    public static string Update(
        string? schema,
        string table,
        QueryResult result,
        int rowIndex,
        IReadOnlyCollection<string> keyColumns)
    {
        var row = Row(result, rowIndex);
        var set = new List<string>();
        var where = new List<string>();

        for (var i = 0; i < row.Length; i++)
        {
            var column = result.Columns[i].Name;
            var pair = Quote(column) + " = " + Literal(row[i]);
            if (keyColumns.Contains(column, StringComparer.OrdinalIgnoreCase))
            {
                where.Add(pair);
            }
            else
            {
                set.Add(pair);
            }
        }

        var text = "update " + Qualified(schema, table) + " set " + string.Join(", ", set);
        return where.Count == 0 ? text + ";" : text + " where " + string.Join(" and ", where) + ";";
    }

    /// <summary>单个值写成 SQL 字面量；未知类型按文本加引号，不猜。</summary>
    public static string Literal(object? value) => Literal(value, SqlDialect.Postgres);

    public static string Literal(object? value, SqlDialect dialect)
    {
        switch (value)
        {
            case null or DBNull:
                return "NULL";
            case bool flag:
                return flag ? BooleanTrue(dialect) : BooleanFalse(dialect);
            case string text:
                return QuoteText(text);
            case char ch:
                return QuoteText(ch.ToString());
            case byte[] bytes:
                return BlobLiteral(bytes, dialect);
            case DateTime time:
                return QuoteText(time.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture)) + Cast(dialect, "timestamp");
            case DateTimeOffset offset:
                return QuoteText(offset.ToString("yyyy-MM-dd HH:mm:ss.ffffffzzz", CultureInfo.InvariantCulture)) + Cast(dialect, "timestamptz");
            case DateOnly date:
                return QuoteText(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) + Cast(dialect, "date");
            case TimeOnly clock:
                return QuoteText(clock.ToString("HH:mm:ss.ffffff", CultureInfo.InvariantCulture)) + Cast(dialect, "time");
            case TimeSpan span:
                return QuoteText(span.ToString("c", CultureInfo.InvariantCulture)) + Cast(dialect, "interval");
            case sbyte or byte or short or ushort or int or uint or long or ulong
                or float or double or decimal:
                return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "NULL";
            default:
                return QuoteText(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
        }
    }

    /// <summary>SQLite 用动态类型，不做显式转换；PostgreSQL 补上类型避免时区歧义；MySQL/SQL Server 不补。</summary>
    private static string Cast(SqlDialect dialect, string type) =>
        dialect == SqlDialect.Postgres ? "::" + type : string.Empty;

    private static string BooleanTrue(SqlDialect dialect) => dialect switch
    {
        SqlDialect.SqlServer => "1",
        _ => "true",
    };

    private static string BooleanFalse(SqlDialect dialect) => dialect switch
    {
        SqlDialect.SqlServer => "0",
        _ => "false",
    };

    private static string BlobLiteral(byte[] bytes, SqlDialect dialect) => dialect switch
    {
        SqlDialect.Sqlite or SqlDialect.MySql => "X'" + Convert.ToHexString(bytes) + "'",
        SqlDialect.SqlServer => "0x" + Convert.ToHexString(bytes),
        _ => QuoteText("\\x" + Convert.ToHexString(bytes).ToLowerInvariant()) + "::bytea",
    };

    /// <summary>标识符按方言加引号；PostgreSQL/SQLite 双引号，MySQL 反引号，SQL Server 方括号。</summary>
    public static string Quote(string identifier, SqlDialect dialect) => dialect switch
    {
        SqlDialect.MySql => "`" + identifier.Replace("`", "``", StringComparison.Ordinal) + "`",
        SqlDialect.SqlServer => "[" + identifier.Replace("]", "]]", StringComparison.Ordinal) + "]",
        _ => "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"",
    };

    /// <summary>PostgreSQL 口径的双引号引用，供既有单条复制链路沿用。</summary>
    public static string Quote(string identifier) => Quote(identifier, SqlDialect.Postgres);

    private static string Qualified(string? schema, string table, SqlDialect dialect) =>
        string.IsNullOrEmpty(schema)
            ? Quote(table, dialect)
            : Quote(schema, dialect) + "." + Quote(table, dialect);

    /// <summary>对外暴露的限定表名引用（按方言）。</summary>
    public static string QualifiedInternal(string? schema, string table, SqlDialect dialect) =>
        Qualified(schema, table, dialect);

    private static string Qualified(string? schema, string table) => Qualified(schema, table, SqlDialect.Postgres);

    private static string QuoteText(string value)
    {
        var builder = new StringBuilder(value.Length + 2);
        builder.Append('\'');
        foreach (var ch in value)
        {
            if (ch == '\'')
            {
                builder.Append('\'');
            }

            builder.Append(ch);
        }

        builder.Append('\'');
        return builder.ToString();
    }

    private static object?[] Row(QueryResult result, int rowIndex)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (rowIndex < 0 || rowIndex >= result.Rows.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(rowIndex), "行号超出结果集范围");
        }

        return result.Rows[rowIndex];
    }
}
