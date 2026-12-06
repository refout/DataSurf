using DataSurf.Abstractions;

namespace DataSurf.Core.Schema.Batch;

/// <summary>勾选参与批量操作的一个对象。</summary>
public sealed record BatchSelection(string Schema, string Name, string Kind);

/// <summary>批量操作生成的一条语句；Sql 为 null 表示该方言不支持此动作。</summary>
public sealed record BatchStatement(string Action, string Object, string? Sql, string Note);

/// <summary>一批批量操作的结果语句集合，按动作分组。</summary>
public sealed record BatchPlan(IReadOnlyList<BatchStatement> Statements)
{
    /// <summary>指定动作的语句。</summary>
    public IReadOnlyList<BatchStatement> ByAction(string action) =>
        Statements.Where(s => s.Action.Equals(action, StringComparison.OrdinalIgnoreCase)).ToList();
}

/// <summary>
/// 批量结构动作：批量重命名、批量改 schema、批量导出 DDL。
/// 方言不支持的动作如实返回 Sql=null 与说明，不拼假语句。
/// </summary>
public static class BatchOperations
{
    /// <summary>批量重命名：生成各对象的 rename 语句。</summary>
    public static BatchPlan Rename(ISqlDialect dialect, IReadOnlyList<(BatchSelection Selection, string NewName)> pairs)
    {
        ArgumentNullException.ThrowIfNull(dialect);
        ArgumentNullException.ThrowIfNull(pairs);

        var statements = pairs.Select(pair => RenameOne(dialect, pair.Selection, pair.NewName)).ToList();
        return new BatchPlan(statements);
    }

    /// <summary>批量改 schema：生成各对象的 move schema 语句。</summary>
    public static BatchPlan ChangeSchema(ISqlDialect dialect, IReadOnlyList<(BatchSelection Selection, string NewSchema)> pairs)
    {
        ArgumentNullException.ThrowIfNull(dialect);
        ArgumentNullException.ThrowIfNull(pairs);

        var statements = pairs.Select(pair => ChangeSchemaOne(dialect, pair.Selection, pair.NewSchema)).ToList();
        return new BatchPlan(statements);
    }

    /// <summary>批量导出 DDL：把导出结果收为 export-ddl 语句。</summary>
    public static BatchPlan ExportDdl(IReadOnlyList<Ddl.ExportedDdl> exported)
    {
        ArgumentNullException.ThrowIfNull(exported);
        var statements = exported
            .Select(ddl => new BatchStatement("export-ddl", ddl.QualifiedName, ddl.Ddl, ddl.Note))
            .ToList();
        return new BatchPlan(statements);
    }

    private static BatchStatement RenameOne(ISqlDialect dialect, BatchSelection selection, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
        {
            throw new ArgumentException("新对象名不能为空", nameof(newName));
        }

        var bare = dialect.Quote(selection.Name);
        var qualified = dialect.Id.Equals("sqlite", StringComparison.OrdinalIgnoreCase)
            ? bare
            : dialect.Quote(selection.Schema) + "." + bare;
        var sql = dialect.Id switch
        {
            "mysql" => "rename table " + qualified + " to " + dialect.Quote(selection.Schema) + "." + dialect.Quote(newName),
            "sqlserver" or "mssql" => "exec sp_rename N'" + selection.Schema + "." + selection.Name + "', N'" + newName + "'",
            "sqlite" => "alter table " + bare + " rename to " + dialect.Quote(newName),
            _ => "alter table " + qualified + " rename to " + dialect.Quote(newName),
        };

        return new BatchStatement("rename", qualified, sql, "重命名为 " + newName);
    }

    private static BatchStatement ChangeSchemaOne(ISqlDialect dialect, BatchSelection selection, string newSchema)
    {
        if (string.IsNullOrWhiteSpace(newSchema))
        {
            throw new ArgumentException("目标 schema 不能为空", nameof(newSchema));
        }

        var qualified = dialect.Quote(selection.Schema) + "." + dialect.Quote(selection.Name);
        string? sql = dialect.Id switch
        {
            "postgres" => "alter table " + qualified + " set schema " + dialect.Quote(newSchema),
            "sqlserver" or "mssql" => "alter schema " + dialect.Quote(newSchema)
                                      + " transfer " + dialect.Quote(selection.Schema) + "." + dialect.Quote(selection.Name),
            _ => null,
        };

        var note = sql is null
            ? dialect.Id + " 不支持跨 schema 移动对象"
            : "移动到 schema " + newSchema;
        return new BatchStatement("change-schema", qualified, sql, note);
    }
}
