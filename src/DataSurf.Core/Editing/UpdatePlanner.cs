using System.Text;
using DataSurf.Abstractions;

namespace DataSurf.Core.Editing;


/// <summary>一个单元格的修改。值为 null 表示写入 SQL NULL。</summary>
public sealed record CellChange(string Column, object? Value);

/// <summary>计划好的 UPDATE 与其参数。SQL 里没有任何拼接进来的用户值。</summary>
public sealed record PlannedUpdate(string Sql, IReadOnlyList<object?> Parameters);

/// <summary>
/// 把“某行的某几个单元格改成了什么”翻译成一条带参数的 UPDATE。
/// 只按主键定位行：没有主键就直接拒绝，不做全表条件猜测。
/// </summary>
public static class UpdatePlanner
{
    public static PlannedUpdate Plan(
        string schema,
        string table,
        IReadOnlyList<ColumnInfo> columns,
        IReadOnlyDictionary<string, object?> originalValues,
        IReadOnlyList<CellChange> changes,
        SqlParameterStyle style = SqlParameterStyle.Named)
    {
        if (changes.Count == 0)
        {
            throw new ProviderException(ProviderErrorKind.Unknown, "没有要提交的修改");
        }

        var byName = columns.ToDictionary(static column => column.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var change in changes)
        {
            if (!byName.ContainsKey(change.Column))
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "表里没有这一列：" + change.Column);
            }

            if (byName[change.Column].IsPrimaryKey)
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "主键列不能就地修改：" + change.Column + "（删除后重插或直接写 SQL）");
            }
        }

        var primaryKeys = columns.Where(static column => column.IsPrimaryKey).ToArray();
        if (primaryKeys.Length == 0)
        {
            throw new ProviderException(ProviderErrorKind.Unknown, "表 " + Qualified(schema, table) + " 没有主键，无法定位要修改的行");
        }

        var parameters = new List<object?>();
        var assignments = new List<string>();
        foreach (var change in changes)
        {
            parameters.Add(ValueCoercion.Coerce(change.Value, byName[change.Column]));
            assignments.Add(Quote(change.Column) + " = " + Placeholder(style, parameters.Count));
        }

        var conditions = new List<string>();
        foreach (var key in primaryKeys)
        {
            if (!originalValues.TryGetValue(key.Name, out var keyValue) || keyValue is null)
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "缺少主键值：" + key.Name + "，无法定位要修改的行");
            }

            parameters.Add(ValueCoercion.Coerce(keyValue, key));
            conditions.Add(Quote(key.Name) + " = " + Placeholder(style, parameters.Count));
        }

        var sql = new StringBuilder()
            .Append("update ").Append(Qualified(schema, table))
            .Append(" set ").Append(string.Join(", ", assignments))
            .Append(" where ").Append(string.Join(" and ", conditions))
            .ToString();

        return new PlannedUpdate(sql, parameters);
    }

    /// <summary>
    /// 普通参数化赋值与“置默认值”列混合：先按 <see cref="Plan"/> 生成参数化 UPDATE，
    /// 再把 <paramref name="defaultColumns"/> 以 <c>"col" = DEFAULT</c> 并入 SET 子句。
    /// 默认列不产生绑定参数；SQLite 等不支持该语法的方言由上层拒绝。
    /// </summary>
    public static PlannedUpdate PlanWithDefaults(
        string schema,
        string table,
        IReadOnlyList<ColumnInfo> columns,
        IReadOnlyDictionary<string, object?> originalValues,
        IReadOnlyList<CellChange> changes,
        IReadOnlyList<string> defaultColumns,
        SqlParameterStyle style = SqlParameterStyle.Named)
    {
        var plan = Plan(schema, table, columns, originalValues, changes, style);
        if (defaultColumns.Count == 0)
        {
            return plan;
        }

        var defaults = string.Join(", ", defaultColumns.Select(static column => Quote(column) + " = DEFAULT"));
        var sql = plan.Sql.Replace(" where ", ", " + defaults + " where ", StringComparison.OrdinalIgnoreCase);
        return new PlannedUpdate(sql, plan.Parameters);
    }

    /// <summary>标识符一律加双引号并把内部双引号翻倍；schema 为空时只写表名。</summary>
    public static string Qualified(string schema, string table) =>
        string.IsNullOrWhiteSpace(schema) ? Quote(table) : Quote(schema) + "." + Quote(table);

    public static string Quote(string identifier) => '"' + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + '"';

    private static string Placeholder(SqlParameterStyle style, int index) =>
        style == SqlParameterStyle.Named ? "@p" + index : "$" + index;
}
