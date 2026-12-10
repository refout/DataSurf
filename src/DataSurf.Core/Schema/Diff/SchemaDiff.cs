using System.Text;
using DataSurf.Abstractions;

namespace DataSurf.Core.Schema.Diff;

/// <summary>编辑中的一列：现有列改属性，新列直接加进来。</summary>
public sealed record ColumnSpec(string Name, string TypeName, bool Nullable, bool Drop = false);

/// <summary>一个索引的期望状态。</summary>
public sealed record IndexSpec(string Name, IReadOnlyList<string> Columns, bool Unique = false);

/// <summary>
/// 结构变更的 DDL 生成。只做加列、删列、改类型/可空、加删索引，
/// 不碰存储过程，也不生成数据迁移。
/// </summary>
public static class SchemaDiff
{
    /// <summary>
    /// 按现有列/索引与期望状态生成加列、删列、改类型/可空、加删索引的 DDL；不碰存储过程，也不生成数据迁移。
    /// </summary>
    /// <param name="providerId">提供方标识，SQLite 改类型会被拒绝。</param>
    /// <param name="schema">表所在模式。</param>
    /// <param name="table">表名。</param>
    /// <param name="current">现有列元数据。</param>
    /// <param name="desired">期望的列状态。</param>
    /// <param name="currentIndexes">现有索引元数据。</param>
    /// <param name="desiredIndexes">期望的索引状态。</param>
    /// <returns>待执行的 DDL 语句清单。</returns>
    /// <exception cref="ProviderException">SQLite 下需要修改列类型。</exception>
    public static IReadOnlyList<string> Build(
        string providerId,
        string schema,
        string table,
        IReadOnlyList<ColumnInfo> current,
        IReadOnlyList<ColumnSpec> desired,
        IReadOnlyList<IndexInfo> currentIndexes,
        IReadOnlyList<IndexSpec> desiredIndexes)
    {
        var statements = new List<string>();
        var qualified = Quote(schema) + "." + Quote(table);
        var existing = current.ToDictionary(column => column.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var column in desired)
        {
            if (column.Drop)
            {
                if (existing.ContainsKey(column.Name))
                {
                    statements.Add("alter table " + qualified + " drop column " + Quote(column.Name));
                }

                continue;
            }

            if (!existing.TryGetValue(column.Name, out var old))
            {
                var add = "alter table " + qualified + " add column " + Quote(column.Name) + " " + column.TypeName;
                if (!column.Nullable)
                {
                    add += " not null";
                }

                statements.Add(add);
                continue;
            }

            if (!old.TypeName.Equals(column.TypeName, StringComparison.OrdinalIgnoreCase))
            {
                if (providerId.Equals("sqlite", StringComparison.OrdinalIgnoreCase))
                {
                    throw new ProviderException(ProviderErrorKind.Unknown, "SQLite 不支持修改列类型：" + column.Name);
                }

                statements.Add("alter table " + qualified + " alter column " + Quote(column.Name)
                               + " type " + column.TypeName);
            }

            if (old.Nullable != column.Nullable)
            {
                statements.Add("alter table " + qualified + " alter column " + Quote(column.Name)
                               + (column.Nullable ? " drop not null" : " set not null"));
            }
        }

        var keptIndexes = desiredIndexes.ToDictionary(index => index.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var index in currentIndexes)
        {
            if (index.IsPrimary)
            {
                continue;
            }

            if (!keptIndexes.ContainsKey(index.Name))
            {
                statements.Add("drop index " + Quote(schema) + "." + Quote(index.Name));
            }
        }

        var currentNames = currentIndexes.Select(index => index.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var index in desiredIndexes)
        {
            if (currentNames.Contains(index.Name))
            {
                continue;
            }

            statements.Add("create " + (index.Unique ? "unique " : string.Empty) + "index " + Quote(index.Name)
                           + " on " + qualified + " (" + string.Join(", ", index.Columns.Select(Quote)) + ")");
        }

        return statements;
    }

    /// <summary>结构摘要：提交前与提交时各算一次，不一致就中止。</summary>
    public static string Fingerprint(IReadOnlyList<ColumnInfo> columns, IReadOnlyList<IndexInfo> indexes)
    {
        var builder = new StringBuilder();
        foreach (var column in columns.OrderBy(column => column.Name, StringComparer.Ordinal))
        {
            builder.Append(column.Name).Append('|').Append(column.TypeName).Append('|')
                .Append(column.Nullable).Append(';');
        }

        foreach (var index in indexes.OrderBy(index => index.Name, StringComparer.Ordinal))
        {
            builder.Append(index.Name).Append('|').Append(string.Join(",", index.Columns)).Append(';');
        }

        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
    }

    /// <summary>有数据的表加非空且无默认值的列，直接拒绝并给出两条出路。</summary>
    public static void EnsureAddable(
        IReadOnlyList<ColumnInfo> current,
        IReadOnlyList<ColumnSpec> desired,
        bool hasRows)
    {
        if (!hasRows)
        {
            return;
        }

        var existing = current.Select(column => column.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var column in desired)
        {
            if (column.Drop || existing.Contains(column.Name) || column.Nullable)
            {
                continue;
            }

            throw new ProviderException(
                ProviderErrorKind.Constraint,
                "表里已有数据，新增列 " + column.Name + " 不能既非空又无默认值；给它一个默认值，或先加可空列再回填后收紧");
        }
    }

    private static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
