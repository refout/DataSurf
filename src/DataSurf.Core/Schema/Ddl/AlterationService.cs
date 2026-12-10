using DataSurf.Abstractions;
using DataSurf.Core.Schema.Diff;

namespace DataSurf.Core.Schema.Ddl;

/// <summary>结构变更约束类别：CHECK、唯一、主键、外键。</summary>
/// <summary>结构变更约束类别。</summary>
public enum AlterConstraintKind
{
    /// <summary>CHECK 校验约束。</summary>
    Check,

    /// <summary>唯一约束。</summary>
    Unique,

    /// <summary>主键约束。</summary>
    PrimaryKey,

    /// <summary>外键约束。</summary>
    ForeignKey,
}

/// <summary>目录回读到的一条约束：名、类别、服务器定义原文。</summary>
public sealed record ConstraintRow(string Name, AlterConstraintKind Kind, string Definition);

/// <summary>
/// 对象变更的 DDL 生成与目录回读：注释写回、约束增删、外键/主键摘除。
/// 只拼语句和查系统目录，不接确认弹窗；方言不支持的动作返回空语句列表，
/// 调用方据此提示“当前数据源不支持”，不在别的库上碰运气。
/// </summary>
public static class AlterationService
{
    /// <summary>生成表注释写回语句；方言不支持时返回空列表。</summary>
    public static IReadOnlyList<string> CommentOnTable(
        ISqlDialect dialect,
        string container,
        string name,
        string? comment)
    {
        ArgumentNullException.ThrowIfNull(dialect);
        var qualified = SchemaActions.QuoteQualified(dialect, container, name);
        var text = comment?.Trim() ?? string.Empty;

        return dialect.Id switch
        {
            "mysql" => new[] { "alter table " + qualified + " comment " + QuoteText(text) + ";" },
            "postgres" or "ansi" or "sqlite" => new[]
            {
                "comment on table " + qualified + " is " + (text.Length == 0 ? "null" : QuoteText(text)) + ";",
            },
            _ => Array.Empty<string>(),
        };
    }

    /// <summary>生成添加约束语句；外键目标由 <paramref name="refQualified"/> 与 <paramref name="refColumns"/> 给出。</summary>
    public static IReadOnlyList<string> AddConstraint(
        ISqlDialect dialect,
        string container,
        string name,
        AlterConstraintKind kind,
        string constraintName,
        IReadOnlyList<string> columns,
        string? expression = null,
        string? refQualified = null,
        IReadOnlyList<string>? refColumns = null)
    {
        ArgumentNullException.ThrowIfNull(dialect);
        ArgumentException.ThrowIfNullOrWhiteSpace(constraintName);
        var qualified = SchemaActions.QuoteQualified(dialect, container, name);
        var quotedColumns = string.Join(", ", columns.Select(dialect.Quote));
        var body = "constraint " + dialect.Quote(constraintName) + " ";

        var clause = kind switch
        {
            AlterConstraintKind.Check => "check (" + (expression?.Trim() ?? string.Empty) + ")",
            AlterConstraintKind.Unique => "unique (" + quotedColumns + ")",
            AlterConstraintKind.PrimaryKey => "primary key (" + quotedColumns + ")",
            AlterConstraintKind.ForeignKey => "foreign key (" + quotedColumns + ") references "
                + refQualified + " (" + string.Join(", ", (refColumns ?? Array.Empty<string>()).Select(dialect.Quote)) + ")",
            _ => string.Empty,
        };

        if (clause.Length == 0)
        {
            return Array.Empty<string>();
        }

        return new[] { "alter table " + qualified + " add " + body + clause + ";" };
    }

    /// <summary>生成摘除约束语句；MySQL 外键走 drop foreign key，其余走 drop index。</summary>
    public static string DropConstraint(
        ISqlDialect dialect,
        string container,
        string name,
        string constraintName,
        AlterConstraintKind? kind)
    {
        ArgumentNullException.ThrowIfNull(dialect);
        var qualified = SchemaActions.QuoteQualified(dialect, container, name);
        var quoted = dialect.Quote(constraintName);
        return dialect.Id switch
        {
            "mysql" => kind == AlterConstraintKind.ForeignKey
                ? "alter table " + qualified + " drop foreign key " + quoted + ";"
                : "alter table " + qualified + " drop index " + quoted + ";",
            _ => "alter table " + qualified + " drop constraint " + quoted + ";",
        };
    }

    /// <summary>回读表上现有约束；方言目录不可用或查询失败时返回空列表。</summary>
    public static async Task<IReadOnlyList<ConstraintRow>> ReadConstraintsAsync(
        IDbSession session,
        string container,
        string name,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        var sql = CatalogSqlFor(session.Dialect, container, name);
        if (sql is null)
        {
            return Array.Empty<ConstraintRow>();
        }

        var result = await session.ExecuteAsync(sql, cancellationToken);
        var rows = new List<ConstraintRow>();
        foreach (var row in result.Rows)
        {
            var constraintName = Convert.ToString(row[0]) ?? string.Empty;
            if (constraintName.Length == 0)
            {
                continue;
            }

            var kindText = result.Columns.Count > 1 ? Convert.ToString(row[1]) ?? string.Empty : string.Empty;
            var definition = result.Columns.Count > 2 ? Convert.ToString(row[2]) ?? string.Empty : string.Empty;
            rows.Add(new ConstraintRow(constraintName, MapKind(session.Dialect.Id, kindText), definition));
        }

        return rows;
    }

    /// <summary>回读表注释；方言不支持或读不到返回 null。</summary>
    public static async Task<string?> ReadTableCommentAsync(
        IDbSession session,
        string container,
        string name,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        var sql = CommentSqlFor(session.Dialect, container, name);
        if (sql is null)
        {
            return null;
        }

        var result = await session.ExecuteAsync(sql, cancellationToken);
        return result.Rows.Count == 0 ? null : Convert.ToString(result.Rows[0][0]);
    }

    private static string? CatalogSqlFor(ISqlDialect dialect, string container, string name)
    {
        var schema = QuoteText(container);
        var table = QuoteText(name);
        return dialect.Id switch
        {
            "postgres" or "ansi" =>
                "select con.conname, con.contype, coalesce(pg_get_constraintdef(con.oid), '')"
                + " from pg_constraint con"
                + " join pg_class c on c.oid = con.conrelid"
                + " join pg_namespace n on n.oid = c.relnamespace"
                + " where n.nspname = " + schema
                + " and c.relname = " + table
                + " order by con.conname",
            "mysql" =>
                "select constraint_name, constraint_type, ''"
                + " from information_schema.table_constraints"
                + " where table_schema = " + schema
                + " and table_name = " + table
                + " order by constraint_name",
            "sqlserver" =>
                "select name, 'PK', '' from sys.key_constraints kc"
                + " join sys.tables t on t.object_id = kc.parent_object_id"
                + " join sys.schemas s on s.schema_id = t.schema_id"
                + " where s.name = " + schema + " and t.name = " + table
                + " union all"
                + " select name, 'FK', '' from sys.foreign_keys fk"
                + " join sys.tables t on t.object_id = fk.parent_object_id"
                + " join sys.schemas s on s.schema_id = t.schema_id"
                + " where s.name = " + schema + " and t.name = " + table
                + " union all"
                + " select name, 'CHECK', '' from sys.check_constraints cc"
                + " join sys.tables t on t.object_id = cc.parent_object_id"
                + " join sys.schemas s on s.schema_id = t.schema_id"
                + " where s.name = " + schema + " and t.name = " + table
                + " order by name",
            _ => null,
        };
    }

    private static string? CommentSqlFor(ISqlDialect dialect, string container, string name)
    {
        var schema = QuoteText(container);
        var table = QuoteText(name);
        return dialect.Id switch
        {
            "postgres" or "ansi" =>
                "select obj_description(c.oid, 'pg_class')"
                + " from pg_class c"
                + " join pg_namespace n on n.oid = c.relnamespace"
                + " where n.nspname = " + schema
                + " and c.relname = " + table,
            "mysql" =>
                "select table_comment from information_schema.tables"
                + " where table_schema = " + schema
                + " and table_name = " + table,
            _ => null,
        };
    }

    private static AlterConstraintKind MapKind(string dialectId, string kindText)
    {
        var text = kindText.Trim().ToLowerInvariant();
        if (dialectId == "postgres" || dialectId == "ansi")
        {
            return text switch
            {
                "p" => AlterConstraintKind.PrimaryKey,
                "u" => AlterConstraintKind.Unique,
                "f" => AlterConstraintKind.ForeignKey,
                "c" => AlterConstraintKind.Check,
                _ => AlterConstraintKind.Check,
            };
        }

        return text switch
        {
            "primary key" => AlterConstraintKind.PrimaryKey,
            "unique" or "uq" => AlterConstraintKind.Unique,
            "foreign key" or "fk" => AlterConstraintKind.ForeignKey,
            _ => AlterConstraintKind.Check,
        };
    }

    private static string QuoteText(string value) =>
        "'" + (value ?? string.Empty).Replace("'", "''", StringComparison.Ordinal) + "'";
}
