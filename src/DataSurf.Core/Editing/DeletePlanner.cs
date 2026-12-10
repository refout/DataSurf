using System.Text;
using DataSurf.Abstractions;

namespace DataSurf.Core.Editing;

/// <summary>
/// 按主键删一行。和 UPDATE 一样，条件只来自主键值，值全部走参数，不拼接用户输入。
/// </summary>
public sealed record PlannedDelete(string Sql, IReadOnlyList<object?> Parameters);

/// <summary>按主键值生成参数化 DELETE 语句；条件值全部绑定参数，不拼接用户输入。</summary>
public static class DeletePlanner
{
    /// <summary>
    /// 根据表结构与原主键值规划一条删除语句。
    /// </summary>
    /// <param name="schema">所在模式，可为空。</param>
    /// <param name="table">表名。</param>
    /// <param name="columns">表列元数据，用于识别主键列。</param>
    /// <param name="originalValues">待删行的原始值，按键名取主键值。</param>
    /// <param name="style">参数占位符风格。</param>
    /// <returns>含 SQL 文本与绑定参数的删除计划。</returns>
    /// <exception cref="ProviderException">表无主键，或缺少某个主键值。</exception>
    public static PlannedDelete Plan(
        string schema,
        string table,
        IReadOnlyList<ColumnInfo> columns,
        IReadOnlyDictionary<string, object?> originalValues,
        SqlParameterStyle style = SqlParameterStyle.Named)
    {
        var primaryKeys = columns.Where(static column => column.IsPrimaryKey).ToArray();
        if (primaryKeys.Length == 0)
        {
            throw new ProviderException(ProviderErrorKind.Unknown, "表 " + Qualified(schema, table) + " 没有主键，无法定位要删除的行");
        }

        var parameters = new List<object?>();
        var conditions = new List<string>();
        foreach (var key in primaryKeys)
        {
            if (!originalValues.TryGetValue(key.Name, out var value) || value is null)
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "缺少主键值：" + key.Name + "，无法定位要删除的行");
            }

            parameters.Add(ValueCoercion.Coerce(value, key));
            conditions.Add(Quote(key.Name) + " = " + Placeholder(style, parameters.Count));
        }

        var sql = new StringBuilder()
            .Append("delete from ").Append(Qualified(schema, table))
            .Append(" where ").Append(string.Join(" and ", conditions))
            .ToString();
        return new PlannedDelete(sql, parameters);
    }

    private static string Qualified(string schema, string table) =>
        string.IsNullOrWhiteSpace(schema) ? Quote(table) : Quote(schema) + "." + Quote(table);

    private static string Quote(string identifier) => '"' + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + '"';

    private static string Placeholder(SqlParameterStyle style, int index) =>
        style == SqlParameterStyle.Named ? "@p" + index : "$" + index;
}
