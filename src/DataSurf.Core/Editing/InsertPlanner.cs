using System.Text;
using DataSurf.Abstractions;
using DataSurf.Core.Sql;

namespace DataSurf.Core.Editing;

/// <summary>一条 INSERT 及其参数；列名与值都不拼进 SQL 文本。</summary>
public sealed record PlannedInsert(string Sql, IReadOnlyList<object?> Parameters);

/// <summary>按单元格修改生成参数化 INSERT 语句；列名与值都不拼进 SQL 文本。</summary>
public static class InsertPlanner
{
    /// <summary>
    /// 根据表结构与待写入单元格规划一条插入语句。
    /// </summary>
    /// <param name="schema">所在模式，可为空。</param>
    /// <param name="table">表名。</param>
    /// <param name="columns">表列元数据，用于校验列名与做类型转换。</param>
    /// <param name="values">待写入的单元格；为空时生成 <c>default values</c>。</param>
    /// <param name="style">参数占位符风格。</param>
    /// <param name="dialect">SQL 方言，决定标识符引用方式。</param>
    /// <returns>含 SQL 文本与绑定参数的插入计划。</returns>
    /// <exception cref="ProviderException">待写入的列在表中不存在。</exception>
    public static PlannedInsert Plan(
        string schema,
        string table,
        IReadOnlyList<ColumnInfo> columns,
        IReadOnlyList<CellChange> values,
        SqlParameterStyle style = SqlParameterStyle.Named,
        SqlDialect dialect = SqlDialect.Postgres)
    {
        var byName = columns.ToDictionary(static column => column.Name, StringComparer.OrdinalIgnoreCase);
        var names = new List<string>();
        var parameters = new List<object?>();
        foreach (var value in values)
        {
            if (!byName.TryGetValue(value.Column, out var column))
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "表里没有这一列：" + value.Column);
            }

            names.Add(Quote(column.Name, dialect));
            parameters.Add(ValueCoercion.Coerce(value.Value, column));
        }

        var target = Qualified(schema, table, dialect);
        var sql = names.Count == 0
            ? "insert into " + target + " default values"
            : new StringBuilder()
                .Append("insert into ").Append(target)
                .Append(" (").Append(string.Join(", ", names)).Append(')')
                .Append(" values (")
                .Append(string.Join(", ", Enumerable.Range(1, parameters.Count).Select(index => Placeholder(style, index))))
                .Append(')')
                .ToString();
        return new PlannedInsert(sql, parameters);
    }

    private static string Qualified(string schema, string table, SqlDialect dialect) =>
        string.IsNullOrWhiteSpace(schema) ? Quote(table, dialect) : Quote(schema, dialect) + "." + Quote(table, dialect);

    private static string Quote(string identifier, SqlDialect dialect) => CopyAsSql.Quote(identifier, dialect);

    private static string Placeholder(SqlParameterStyle style, int index) =>
        style == SqlParameterStyle.Named ? "@p" + index : "$" + index;
}
