using System.Text;
using DataSurf.Abstractions;
using DataSurf.Core.Localization;
using DataSurf.Core.Sql;

namespace DataSurf.Core.Editing;


/// <summary>一个单元格的修改。值为 null 表示写入 SQL NULL。</summary>
public sealed record CellChange(string Column, object? Value);

/// <summary>计划好的 UPDATE 与其参数。SQL 里没有任何拼接进来的用户值。</summary>
public sealed record PlannedUpdate(string Sql, IReadOnlyList<object?> Parameters);

/// <summary>
/// 把“某行的某几个单元格要写入的值”翻译成一条带参数的 UPDATE。
/// 只按主键定位行：没有主键就直接拒绝，不做全表条件猜测。
/// </summary>
public static class UpdatePlanner
{
    /// <summary>
    /// 根据单元格修改规划一条按主键定位的参数化 UPDATE；主键列、服务器生成列与计算列就地修改会被拒绝。
    /// </summary>
    /// <param name="schema">所在模式，可为空。</param>
    /// <param name="table">表名。</param>
    /// <param name="columns">表列元数据，用于识别主键、生成列与校验列名。</param>
    /// <param name="originalValues">待改行的原始值，按键名取主键定位值。</param>
    /// <param name="changes">要写入的单元格修改。</param>
    /// <param name="style">参数占位符风格。</param>
    /// <param name="dialect">SQL 方言，决定标识符引用方式。</param>
    /// <returns>含 SQL 文本与绑定参数的更新计划。</returns>
    /// <exception cref="ProviderException">无修改、列不存在、修改主键/生成列，或缺主键值。</exception>
    public static PlannedUpdate Plan(
        string schema,
        string table,
        IReadOnlyList<ColumnInfo> columns,
        IReadOnlyDictionary<string, object?> originalValues,
        IReadOnlyList<CellChange> changes,
        SqlParameterStyle style = SqlParameterStyle.Named,
        SqlDialect dialect = SqlDialect.Postgres)
    {
        if (changes.Count == 0)
        {
            throw new ProviderException(ProviderErrorKind.Unknown, "没有要提交的修改");
        }

        var byName = columns.ToDictionary(static column => column.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var change in changes)
        {
            if (!byName.TryGetValue(change.Column, out var column))
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "表里没有这一列：" + change.Column);
            }

            if (column.IsPrimaryKey)
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "主键列不能就地修改：" + change.Column + "（删除后重插或直接写 SQL）");
            }

            // identity 与 rowversion/timestamp 同属服务器生成列，不进 UPDATE 的 SET。
            if (column.IsIdentity)
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "数据库生成列不能就地修改：" + change.Column + "（标识/行版本列由服务器维护，删除后重插或直接写 SQL）");
            }

            // 目录明确标记的生成/计算列同样不进 SET；状态未知（null）不在此拦，避免把未知当已知。
            if (ColumnEditPolicy.IsReadOnlyGenerated(column))
            {
                throw new ProviderException(
                    ProviderErrorKind.Unknown,
                    LocalizationService.Instance.Get("Edit Generated Column Rejected") + "：" + change.Column);
            }
        }

        var primaryKeys = columns.Where(static column => column.IsPrimaryKey).ToArray();
        if (primaryKeys.Length == 0)
        {
            throw new ProviderException(ProviderErrorKind.Unknown, "表 " + Qualified(schema, table, dialect) + " 没有主键，无法定位要修改的行");
        }

        var parameters = new List<object?>();
        var assignments = new List<string>();
        foreach (var change in changes)
        {
            parameters.Add(ValueCoercion.Coerce(change.Value, byName[change.Column]));
            assignments.Add(Quote(change.Column, dialect) + " = " + Placeholder(style, parameters.Count));
        }

        var conditions = new List<string>();
        foreach (var key in primaryKeys)
        {
            if (!originalValues.TryGetValue(key.Name, out var keyValue) || keyValue is null)
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "缺少主键值：" + key.Name + "，无法定位要修改的行");
            }

            parameters.Add(ValueCoercion.Coerce(keyValue, key));
            conditions.Add(Quote(key.Name, dialect) + " = " + Placeholder(style, parameters.Count));
        }

        var sql = new StringBuilder()
            .Append("update ").Append(Qualified(schema, table, dialect))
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
        SqlParameterStyle style = SqlParameterStyle.Named,
        SqlDialect dialect = SqlDialect.Postgres)
    {
        var plan = Plan(schema, table, columns, originalValues, changes, style, dialect);
        if (defaultColumns.Count == 0)
        {
            return plan;
        }

        var defaults = string.Join(", ", defaultColumns.Select(column => Quote(column, dialect) + " = DEFAULT"));
        var sql = plan.Sql.Replace(" where ", ", " + defaults + " where ", StringComparison.OrdinalIgnoreCase);
        return new PlannedUpdate(sql, plan.Parameters);
    }

    /// <summary>schema 为空时只写表名；标识符按方言引用。</summary>
    public static string Qualified(string schema, string table, SqlDialect dialect) =>
        string.IsNullOrWhiteSpace(schema) ? Quote(table, dialect) : Quote(schema, dialect) + "." + Quote(table, dialect);

    /// <summary>PostgreSQL 口径限定名，供既有单条调用方沿用。</summary>
    public static string Qualified(string schema, string table) => Qualified(schema, table, SqlDialect.Postgres);

    /// <summary>标识符按方言加引号：PG/SQLite 双引号、MySQL 反引号、SQL Server 方括号。</summary>
    public static string Quote(string identifier, SqlDialect dialect) => CopyAsSql.Quote(identifier, dialect);

    /// <summary>PostgreSQL 口径双引号，供既有单条调用方沿用。</summary>
    public static string Quote(string identifier) => Quote(identifier, SqlDialect.Postgres);

    private static string Placeholder(SqlParameterStyle style, int index) =>
        style == SqlParameterStyle.Named ? "@p" + index : "$" + index;
}
