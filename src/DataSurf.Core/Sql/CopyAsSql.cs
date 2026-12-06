using System.Globalization;
using System.Text;
using DataSurf.Abstractions;

namespace DataSurf.Core.Sql;

/// <summary>生成字面量的方言；只有引用方式与时间/二进制的写法不同。</summary>
public enum SqlDialect
{
    Postgres,
    Sqlite,
}

/// <summary>
/// 把结果集里的行还原成 INSERT / UPDATE 文本。
/// 值按类型写成字面量，标识符加双引号，SQLite 与 PostgreSQL 都认这套写法。
/// </summary>
public static class CopyAsSql
{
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
        var names = indexes.Select(index => Quote(result.Columns[index].Name));
        var head = "insert into " + Qualified(schema, table) + " (" + string.Join(", ", names) + ") values (";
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
            var set = targets.Select(index => Quote(result.Columns[index].Name) + " = " + Literal(row[index], dialect));
            var where = keys.Select(index => Quote(result.Columns[index].Name) + " = " + Literal(row[index], dialect));
            statements.Add("update " + Qualified(schema, table)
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
            var where = keys.Select(index => Quote(result.Columns[index].Name) + " = " + Literal(row[index], dialect));
            statements.Add("delete from " + Qualified(schema, table)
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
                return flag ? "true" : "false";
            case string text:
                return QuoteText(text);
            case char ch:
                return QuoteText(ch.ToString());
            case byte[] bytes:
                return dialect == SqlDialect.Sqlite
                    ? "X'" + Convert.ToHexString(bytes) + "'"
                    : QuoteText("\\x" + Convert.ToHexString(bytes).ToLowerInvariant()) + "::bytea";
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

    /// <summary>SQLite 用动态类型，不做显式转换；PostgreSQL 补上类型避免时区歧义。</summary>
    private static string Cast(SqlDialect dialect, string type) =>
        dialect == SqlDialect.Postgres ? "::" + type : string.Empty;

    public static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private static string Qualified(string? schema, string table) =>
        string.IsNullOrEmpty(schema) ? Quote(table) : Quote(schema) + "." + Quote(table);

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
