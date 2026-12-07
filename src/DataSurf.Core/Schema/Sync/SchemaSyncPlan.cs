using System.Text;
using DataSurf.Abstractions;
using DataSurf.Core.Schema.Ddl;
using DataSurf.Core.Schema.Diff;

namespace DataSurf.Core.Schema.Sync;

/// <summary>一条同步语句：分节、所属对象、SQL 正文。</summary>
public sealed record SyncStatement(string Section, string Object, string Sql);

/// <summary>两侧快照的同步计划：差异清单 + 按执行顺序排好的语句。</summary>
public sealed record SchemaSyncPlan(
    IReadOnlyList<SchemaDifference> Differences,
    IReadOnlyList<SyncStatement> Statements,
    int AddCount,
    int AlterCount,
    int DropCount)
{
    /// <summary>拼接成可执行脚本；分节注释保留，语句末尾补分号。</summary>
    public string ToScript()
    {
        if (Statements.Count == 0)
        {
            return "-- 两侧结构一致，没有需要同步的语句";
        }

        var builder = new StringBuilder();
        var sections = new[] { "ADD", "ALTER", "DROP" };
        foreach (var section in sections)
        {
            var sectionStatements = Statements.Where(s => s.Section.Equals(section, StringComparison.OrdinalIgnoreCase)).ToList();
            if (sectionStatements.Count == 0)
            {
                continue;
            }

            builder.Append("-- ── ").Append(section).Append(" ──\n");
            foreach (var statement in sectionStatements)
            {
                builder.Append(statement.Sql.TrimEnd().TrimEnd(';')).AppendLine(";");
            }

            builder.AppendLine();
        }

        return builder.ToString().TrimEnd();
    }
}

/// <summary>
/// 两个快照的同步计划生成：desired 为目标结构，current 为待对齐结构，
/// 语句把 current 带到 desired。DROP 仅在显式开启时生成（结构对比默认保守）。
/// </summary>
public static class SchemaSyncPlanBuilder
{
    /// <summary>
    /// 生成同步计划。
    /// </summary>
    /// <param name="desired">目标结构（源侧快照）。</param>
    /// <param name="current">待对齐结构（目标侧快照）。</param>
    /// <param name="providerId">目标方言标识。</param>
    /// <param name="includeDrops">是否生成 DROP 语句。</param>
    public static SchemaSyncPlan Plan(
        IReadOnlyList<TableSnapshot> desired,
        IReadOnlyList<TableSnapshot> current,
        string providerId,
        bool includeDrops)
    {
        ArgumentNullException.ThrowIfNull(desired);
        ArgumentNullException.ThrowIfNull(current);

        var dialect = SqlDialects.For(providerId);
        var desiredMap = desired.ToDictionary(Key, StringComparer.OrdinalIgnoreCase);
        var currentMap = current.ToDictionary(Key, StringComparer.OrdinalIgnoreCase);

        var differences = new List<SchemaDifference>();
        var statements = new List<SyncStatement>();

        // ADD：desired 有、current 没有的表。
        foreach (var table in desired)
        {
            if (currentMap.ContainsKey(Key(table)))
            {
                continue;
            }

            differences.Add(new SchemaDifference(table.Schema, table.Name, "表", SchemaDiffKind.RightOnly,
                new[] { "目标侧缺少，需要新建" }));
            statements.Add(new SyncStatement("ADD", table.Name, CreateTable(table, dialect)));
        }

        // DROP：current 有、desired 没有的表（保守关闭时只记差异，不生成语句）。
        foreach (var table in current)
        {
            if (desiredMap.ContainsKey(Key(table)))
            {
                continue;
            }

            differences.Add(new SchemaDifference(table.Schema, table.Name, "表", SchemaDiffKind.LeftOnly,
                new[] { includeDrops ? "目标侧多余，需要删除" : "目标侧多余（未开启 DROP，不生成删除语句）" }));
            if (includeDrops)
            {
                statements.Add(new SyncStatement("DROP", table.Name,
                    "drop table " + QualifiedName(dialect, table.Schema, table.Name)));
            }
        }

        foreach (var desiredTable in desired)
        {
            if (!currentMap.TryGetValue(Key(desiredTable), out var currentTable))
            {
                continue;
            }

            CompareColumns(desiredTable, currentTable, dialect, differences, statements, includeDrops);
            CompareIndexes(desiredTable, currentTable, dialect, differences, statements, includeDrops);
        }

        var ordered = OrderStatements(statements);
        return new SchemaSyncPlan(
            differences,
            ordered,
            ordered.Count(static s => s.Section == "ADD"),
            ordered.Count(static s => s.Section == "ALTER"),
            ordered.Count(static s => s.Section == "DROP"));
    }

    private static void CompareColumns(
        TableSnapshot desired,
        TableSnapshot current,
        ISqlDialect dialect,
        List<SchemaDifference> differences,
        List<SyncStatement> statements,
        bool includeDrops)
    {
        var currentColumns = current.Columns.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);
        var details = new List<string>();
        var qualified = QualifiedName(dialect, desired.Schema, desired.Name);

        foreach (var column in desired.Columns)
        {
            if (!currentColumns.TryGetValue(column.Name, out var existing))
            {
                details.Add("列 " + column.Name + "：目标侧缺少（" + column.TypeName + "）");
                var add = "alter table " + qualified + " add column " + dialect.Quote(column.Name) + " " + column.TypeName;
                if (!column.Nullable)
                {
                    add += " not null";
                }

                statements.Add(new SyncStatement("ADD", desired.Name, add));
                continue;
            }

            if (!existing.TypeName.Equals(column.TypeName, StringComparison.OrdinalIgnoreCase))
            {
                details.Add("列 " + column.Name + "：现有 " + existing.TypeName + " → 期望 " + column.TypeName);
                if (!dialect.Id.Equals("sqlite", StringComparison.OrdinalIgnoreCase))
                {
                    statements.Add(new SyncStatement("ALTER", desired.Name,
                        "alter table " + qualified + " alter column " + dialect.Quote(column.Name)
                        + " type " + column.TypeName));
                }
            }

            if (existing.Nullable != column.Nullable)
            {
                details.Add("列 " + column.Name + "：可空 现有 " + (existing.Nullable ? "是" : "否")
                            + " → 期望 " + (column.Nullable ? "是" : "否"));
                statements.Add(new SyncStatement("ALTER", desired.Name,
                    "alter table " + qualified + " alter column " + dialect.Quote(column.Name)
                    + (column.Nullable ? " drop not null" : " set not null")));
            }
        }

        var desiredColumns = desired.Columns.Select(static c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var column in current.Columns.Where(c => !desiredColumns.Contains(c.Name)))
        {
            details.Add("列 " + column.Name + "：目标侧多余");
            if (includeDrops)
            {
                statements.Add(new SyncStatement("DROP", desired.Name,
                    "alter table " + qualified + " drop column " + dialect.Quote(column.Name)));
            }
        }

        if (details.Count > 0)
        {
            differences.Add(new SchemaDifference(desired.Schema, desired.Name, "表", SchemaDiffKind.Changed, details));
        }
    }

    private static void CompareIndexes(
        TableSnapshot desired,
        TableSnapshot current,
        ISqlDialect dialect,
        List<SchemaDifference> differences,
        List<SyncStatement> statements,
        bool includeDrops)
    {
        var currentIndexes = current.Indexes.ToDictionary(i => i.Name, StringComparer.OrdinalIgnoreCase);
        var details = new List<string>();
        var qualified = dialect.Quote(desired.Schema) + "." + dialect.Quote(desired.Name);

        foreach (var index in desired.Indexes)
        {
            if (currentIndexes.ContainsKey(index.Name))
            {
                continue;
            }

            details.Add("索引 " + index.Name + "：目标侧缺少");
            var indexColumns = string.Join(", ", index.Columns.Select(column => dialect.Quote(column)));
            statements.Add(new SyncStatement("ADD", desired.Name,
                "create " + (index.IsUnique ? "unique " : string.Empty) + "index " + dialect.Quote(index.Name)
                + " on " + qualified + " (" + indexColumns + ")"));
        }

        var desiredIndexes = desired.Indexes.Select(static i => i.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var index in current.Indexes.Where(i => !desiredIndexes.Contains(i.Name)))
        {
            details.Add("索引 " + index.Name + "：目标侧多余");
            if (includeDrops)
            {
                statements.Add(new SyncStatement("DROP", desired.Name,
                    "drop index " + QualifiedName(dialect, desired.Schema, index.Name)));
            }
        }

        if (details.Count > 0)
        {
            differences.Add(new SchemaDifference(desired.Schema, desired.Name, "表", SchemaDiffKind.Changed, details));
        }
    }

    private static string CreateTable(TableSnapshot table, ISqlDialect dialect) =>
        TableDdlGenerator.CreateTable(table.Schema, table.Name, table.Columns, dialect,
            qualifySchema: !dialect.Id.Equals("sqlite", StringComparison.OrdinalIgnoreCase));

    private static string QualifiedName(ISqlDialect dialect, string schema, string name) =>
        dialect.Id.Equals("sqlite", StringComparison.OrdinalIgnoreCase)
            ? dialect.Quote(name)
            : dialect.Quote(schema) + "." + dialect.Quote(name);

    private static List<SyncStatement> OrderStatements(IReadOnlyList<SyncStatement> statements)
    {
        // 语句顺序：ADD（建表、加列、加索引）→ ALTER（改属性）→ DROP（删索引、删列、删表）。
        var rank = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["ADD"] = 0,
            ["ALTER"] = 1,
            ["DROP"] = 2,
        };
        return statements.OrderBy(s => rank.GetValueOrDefault(s.Section, 9)).ToList();
    }

    private static string Key(TableSnapshot table) => table.Schema + "." + table.Name;
}
