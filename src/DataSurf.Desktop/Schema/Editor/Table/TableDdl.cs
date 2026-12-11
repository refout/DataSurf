using System.Text;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema.Editor.Table;
/// <summary>
/// 表结构编辑器里的草稿模型。界面只改这些对象，DDL 由 <see cref="TableDdlBuilder"/> 统一生成，
/// 避免“点一下就拼一句 SQL”，预览和执行走同一份语句。
/// </summary>
internal sealed class TableDraft
{
    public string Schema { get; set; } = "public";

    public string OriginalSchema { get; set; } = "public";

    public string Name { get; set; } = string.Empty;

    public string OriginalName { get; set; } = string.Empty;

    public string Comment { get; set; } = string.Empty;

    public string OriginalComment { get; set; } = string.Empty;

    public string Persistence { get; set; } = "PERSISTENT";

    public string Tablespace { get; set; } = string.Empty;

    public string OriginalTablespace { get; set; } = string.Empty;

    public string Owner { get; set; } = string.Empty;

    public string OriginalOwner { get; set; } = string.Empty;

    public string Options { get; set; } = string.Empty;

    public List<ColumnDraft> Columns { get; } = new();

    public List<KeyDraft> Keys { get; } = new();

    public List<IndexDraft> Indexes { get; } = new();

    public List<ForeignKeyDraft> ForeignKeys { get; } = new();

    public List<CheckDraft> Checks { get; } = new();
}

internal sealed class ColumnDraft
{
    public string OriginalName { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string DataType { get; set; } = "bigint";

    public string DefaultExpression { get; set; } = string.Empty;

    public string OriginalDefaultExpression { get; set; } = string.Empty;

    public bool NotNull { get; set; }

    public bool OriginalNotNull { get; set; }

    public string IdentityKind { get; set; } = string.Empty;

    public string OriginalIdentityKind { get; set; } = string.Empty;

    public string IdentityStart { get; set; } = "1";

    public string IdentityIncrement { get; set; } = "1";

    public string IdentityMin { get; set; } = string.Empty;

    public string IdentityMax { get; set; } = string.Empty;

    public string IdentityCache { get; set; } = string.Empty;

    public bool IdentityCycle { get; set; }

    public string Comment { get; set; } = string.Empty;

    public string OriginalComment { get; set; } = string.Empty;

    public bool IsExisting { get; set; }

    public bool IsIdentity => IdentityKind.Length > 0;
}

internal sealed class KeyDraft
{
    public string OriginalName { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public bool Primary { get; set; } = true;

    public bool Deferrable { get; set; }

    public bool InitiallyDeferred { get; set; }

    public string Comment { get; set; } = string.Empty;

    public List<string> Columns { get; } = new();

    public bool IsExisting { get; set; }

    public bool OriginalPrimary { get; set; }
}

internal sealed class IndexDraft
{
    public string OriginalName { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public bool Unique { get; set; }

    public string Method { get; set; } = "btree";

    public string Where { get; set; } = string.Empty;

    public string Comment { get; set; } = string.Empty;

    public List<string> Columns { get; } = new();

    public bool IsExisting { get; set; }
}

internal sealed class ForeignKeyDraft
{
    public string OriginalName { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string RefSchema { get; set; } = "public";

    public string RefTable { get; set; } = string.Empty;

    public string OnDelete { get; set; } = "NO ACTION";

    public string OnUpdate { get; set; } = "NO ACTION";

    public string Comment { get; set; } = string.Empty;

    public List<ForeignKeyColumnPair> Pairs { get; } = new();

    public bool IsExisting { get; set; }
}

internal sealed record ForeignKeyColumnPair(string Column, string RefColumn);

internal sealed class CheckDraft
{
    public string OriginalName { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Expression { get; set; } = string.Empty;

    public string Comment { get; set; } = string.Empty;

    public bool IsExisting { get; set; }
}

/// <summary>
/// DataGrip 预览窗格和 OK 按钮共用的 DDL 生成器。只覆盖 PostgreSQL / SQLite 实际支持的结构，
/// 不去假装支持服务端没有的能力。约束、索引和注释都按 DataGrip 的顺序输出。
/// </summary>
internal static class TableDdlBuilder
{
    private static readonly string[] ForeignKeyActions =
    {
        "NO ACTION",
        "RESTRICT",
        "CASCADE",
        "SET NULL",
        "SET DEFAULT",
    };

    /// <summary>由草稿生成 CREATE 语句序列。</summary>
    /// <param name="draft">表结构草稿。</param>
    /// <param name="providerId">目标提供程序标识。</param>
    /// <returns>按依赖顺序排列的建表语句。</returns>
    public static IReadOnlyList<string> BuildCreate(TableDraft draft, string providerId)
    {
        var statements = new List<string>();
        var table = Qualify(draft.Schema, draft.Name);
        var body = new List<string>();
        foreach (var column in draft.Columns)
        {
            if (string.IsNullOrWhiteSpace(column.Name) || string.IsNullOrWhiteSpace(column.DataType))
            {
                continue;
            }

            body.Add("    " + ColumnDefinition(column, providerId));
        }

        foreach (var key in draft.Keys)
        {
            if (key.Columns.Count == 0)
            {
                continue;
            }

            body.Add("    " + ConstraintDefinition(key));
        }

        foreach (var foreignKey in draft.ForeignKeys)
        {
            if (foreignKey.Pairs.Count == 0 || string.IsNullOrWhiteSpace(foreignKey.RefTable))
            {
                continue;
            }

            body.Add("    " + ForeignKeyDefinition(foreignKey));
        }

        foreach (var check in draft.Checks)
        {
            if (!string.IsNullOrWhiteSpace(check.Expression))
            {
                body.Add("    " + CheckDefinition(check));
            }
        }

        var persistence = draft.Persistence.ToUpperInvariant() switch
        {
            "UNLOGGED" => "unlogged ",
            "TEMPORARY" => "temporary ",
            _ => string.Empty,
        };
        var sql = new StringBuilder();
        sql.Append("create ").Append(persistence).Append("table ").Append(table).Append(" (\n")
            .Append(string.Join(",\n", body)).Append("\n)");
        if (!string.IsNullOrWhiteSpace(draft.Tablespace))
        {
            sql.Append(" tablespace ").Append(Quote(draft.Tablespace));
        }

        if (!string.IsNullOrWhiteSpace(draft.Options))
        {
            sql.Append(" with (").Append(draft.Options.Trim()).Append(')');
        }

        statements.Add(sql.Append(';').ToString());

        if (!string.IsNullOrWhiteSpace(draft.Comment))
        {
            statements.Add("comment on table " + table + " is " + Literal(draft.Comment) + ";");
        }

        foreach (var column in draft.Columns)
        {
            if (!string.IsNullOrWhiteSpace(column.Comment) && !string.IsNullOrWhiteSpace(column.Name))
            {
                statements.Add("comment on column " + table + "." + Quote(column.Name) + " is "
                               + Literal(column.Comment) + ";");
            }
        }

        if (!string.IsNullOrWhiteSpace(draft.Owner))
        {
            statements.Add("alter table " + table + " owner to " + Quote(draft.Owner) + ";");
        }

        foreach (var index in draft.Indexes)
        {
            if (index.Columns.Count > 0 && !string.IsNullOrWhiteSpace(index.Name))
            {
                statements.Add(CreateIndex(draft, index, providerId));
            }
        }

        return statements;
    }

    /// <summary>由草稿与库内现状比对，生成 ALTER 语句序列。</summary>
    /// <param name="draft">表结构草稿。</param>
    /// <param name="currentColumns">现状列信息。</param>
    /// <param name="currentIndexes">现状索引信息。</param>
    /// <param name="currentKeys">现状主键与唯一键。</param>
    /// <param name="currentForeignKeys">现状外键信息。</param>
    /// <param name="currentChecks">现状 CHECK 约束草稿。</param>
    /// <param name="providerId">方言提供方标识。</param>
    public static IReadOnlyList<string> BuildAlter(
        TableDraft draft,
        IReadOnlyList<ColumnInfo> currentColumns,
        IReadOnlyList<IndexInfo> currentIndexes,
        IReadOnlyList<(string Name, bool Primary, IReadOnlyList<string> Columns)> currentKeys,
        IReadOnlyList<ForeignKeyInfo> currentForeignKeys,
        IReadOnlyList<CheckDraft> currentChecks,
        string providerId)
    {
        var statements = new List<string>();
        var oldTable = Qualify(draft.OriginalSchema, draft.OriginalName);
        var table = Qualify(draft.Schema, draft.Name);
        if (!draft.Name.Equals(draft.OriginalName, StringComparison.Ordinal))
        {
            statements.Add("alter table " + oldTable + " rename to " + Quote(draft.Name) + ";");
        }

        if (!draft.Comment.Equals(draft.OriginalComment, StringComparison.Ordinal))
        {
            statements.Add("comment on table " + table + " is "
                           + (string.IsNullOrWhiteSpace(draft.Comment) ? "null" : Literal(draft.Comment)) + ";");
        }

        var existing = currentColumns.ToDictionary(column => column.Name, StringComparer.OrdinalIgnoreCase);
        var desired = draft.Columns.Where(column => column.IsExisting).ToDictionary(
            column => column.OriginalName,
            StringComparer.OrdinalIgnoreCase);
        var removedColumns = currentColumns
            .Where(column => !desired.ContainsKey(column.Name))
            .Select(column => column.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // PostgreSQL 不允许直接删除被约束或索引引用的列。先把引用待删列的
        // 键、外键、CHECK、索引全部摘掉，再删列；否则“删列 + 删约束”的常见
        // 组合会在第一条 drop column 上失败。
        foreach (var key in currentKeys)
        {
            if (key.Columns.Any(removedColumns.Contains))
            {
                statements.Add("alter table " + table + " drop constraint " + Quote(key.Name) + ";");
            }
        }

        foreach (var foreignKey in currentForeignKeys.GroupBy(row => row.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (foreignKey.Any(row => removedColumns.Contains(row.Column)))
            {
                statements.Add("alter table " + table + " drop constraint " + Quote(foreignKey.Key) + ";");
            }
        }

        foreach (var check in currentChecks)
        {
            if (check.Expression
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Any(token => removedColumns.Contains(token.Trim('(', ')', ',', '"'))))
            {
                statements.Add("alter table " + table + " drop constraint " + Quote(check.Name) + ";");
            }
        }

        foreach (var index in currentIndexes.Where(index => !index.IsPrimary))
        {
            if (index.Columns.Any(removedColumns.Contains))
            {
                statements.Add("drop index " + Quote(draft.Schema) + "." + Quote(index.Name) + ";");
            }
        }

        foreach (var column in currentColumns)
        {
            if (removedColumns.Contains(column.Name))
            {
                statements.Add("alter table " + table + " drop column " + Quote(column.Name) + ";");
            }
        }

        foreach (var column in draft.Columns)
        {
            if (!column.IsExisting)
            {
                if (string.IsNullOrWhiteSpace(column.Name) || string.IsNullOrWhiteSpace(column.DataType))
                {
                    continue;
                }

                statements.Add("alter table " + table + " add column " + ColumnDefinition(column, providerId) + ";");
                if (!string.IsNullOrWhiteSpace(column.Comment))
                {
                    statements.Add("comment on column " + table + "." + Quote(column.Name) + " is "
                                   + Literal(column.Comment) + ";");
                }

                continue;
            }

            if (!existing.TryGetValue(column.OriginalName, out var old))
            {
                continue;
            }

            var currentName = column.OriginalName;
            if (!column.Name.Equals(currentName, StringComparison.Ordinal))
            {
                statements.Add("alter table " + table + " rename column " + Quote(currentName) + " to "
                               + Quote(column.Name) + ";");
                currentName = column.Name;
            }

            if (!string.Equals(column.DataType, old.TypeName, StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(column.DataType))
            {
                if (providerId.Equals("sqlite", StringComparison.OrdinalIgnoreCase))
                {
                    throw new ProviderException(ProviderErrorKind.Unknown, "SQLite 不支持修改列类型：" + column.Name);
                }

                statements.Add("alter table " + table + " alter column " + Quote(currentName)
                               + " type " + column.DataType + ";");
            }

            if (column.NotNull != !old.Nullable)
            {
                statements.Add("alter table " + table + " alter column " + Quote(currentName)
                               + (column.NotNull ? " set not null" : " drop not null") + ";");
            }

            var oldDefault = column.OriginalDefaultExpression?.Trim() ?? string.Empty;
            var newDefault = column.DefaultExpression?.Trim() ?? string.Empty;
            if (column.IdentityKind.Length == 0)
            {
                if (!newDefault.Equals(oldDefault, StringComparison.Ordinal))
                {
                    statements.Add("alter table " + table + " alter column " + Quote(currentName)
                                   + (newDefault.Length == 0 ? " drop default" : " set default " + newDefault) + ";");
                }
            }
            else if (column.OriginalIdentityKind.Length == 0)
            {
                statements.Add("alter table " + table + " alter column " + Quote(currentName) + " add "
                               + IdentityClause(column) + ";");
            }
            else if (!column.IdentityKind.Equals(column.OriginalIdentityKind, StringComparison.OrdinalIgnoreCase))
            {
                statements.Add("alter table " + table + " alter column " + Quote(currentName)
                               + " set generated " + (column.IdentityKind == "ALWAYS" ? "always" : "by default") + ";");
            }

            if (!string.Equals(column.Comment, column.OriginalComment, StringComparison.Ordinal))
            {
                statements.Add("comment on column " + table + "." + Quote(currentName) + " is "
                               + (string.IsNullOrWhiteSpace(column.Comment) ? "null" : Literal(column.Comment)) + ";");
            }

            if (column.OriginalIdentityKind.Length > 0 && column.IdentityKind.Length == 0)
            {
                statements.Add("alter table " + table + " alter column " + Quote(currentName) + " drop identity;");
            }
        }

        var desiredKeys = draft.Keys
            .Where(key => !string.IsNullOrWhiteSpace(key.Name) && key.Columns.Count > 0)
            .ToDictionary(key => key.Name, StringComparer.OrdinalIgnoreCase);
        var currentKeyMap = currentKeys
            .Where(key => !string.IsNullOrWhiteSpace(key.Name))
            .ToDictionary(key => key.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var key in currentKeys)
        {
            if (string.IsNullOrWhiteSpace(key.Name)
                || desiredKeys.ContainsKey(key.Name)
                || key.Columns.Any(removedColumns.Contains))
            {
                continue;
            }

            statements.Add("alter table " + table + " drop constraint " + Quote(key.Name) + ";");
        }

        foreach (var key in desiredKeys.Values)
        {
            if (!currentKeyMap.TryGetValue(key.Name, out var old))
            {
                statements.Add("alter table " + table + " add " + ConstraintDefinition(key) + ";");
                continue;
            }

            if (old.Primary != key.Primary
                || !SameColumns(old.Columns, key.Columns)
                || (old.Columns.Any(removedColumns.Contains)))
            {
                if (!old.Columns.Any(removedColumns.Contains))
                {
                    statements.Add("alter table " + table + " drop constraint " + Quote(key.Name) + ";");
                }

                statements.Add("alter table " + table + " add " + ConstraintDefinition(key) + ";");
            }
        }

        var existingIndexes = currentIndexes
            .Where(index => !index.IsPrimary)
            .ToDictionary(index => index.Name, StringComparer.OrdinalIgnoreCase);
        var desiredIndexes = draft.Indexes
            .Where(index => !string.IsNullOrWhiteSpace(index.Name) && index.Columns.Count > 0)
            .ToDictionary(index => index.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var index in existingIndexes.Values)
        {
            if (!desiredIndexes.ContainsKey(index.Name) && !index.Columns.Any(removedColumns.Contains))
            {
                statements.Add("drop index " + Quote(draft.Schema) + "." + Quote(index.Name) + ";");
            }
        }

        foreach (var index in desiredIndexes.Values)
        {
            if (!existingIndexes.TryGetValue(index.Name, out var old))
            {
                statements.Add(CreateIndex(draft, index, providerId));
                continue;
            }

            if (old.IsUnique != index.Unique
                || !old.Columns.SequenceEqual(index.Columns, StringComparer.OrdinalIgnoreCase))
            {
                if (!old.Columns.Any(removedColumns.Contains))
                {
                    statements.Add("drop index " + Quote(draft.Schema) + "." + Quote(index.Name) + ";");
                }

                statements.Add(CreateIndex(draft, index, providerId));
            }
        }

        var existingForeignKeys = currentForeignKeys
            .GroupBy(key => key.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.OrdinalIgnoreCase);
        var desiredForeignKeys = draft.ForeignKeys
            .Where(key => !string.IsNullOrWhiteSpace(key.Name) && key.Pairs.Count > 0)
            .ToDictionary(key => key.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var name in existingForeignKeys.Keys)
        {
            if (!desiredForeignKeys.ContainsKey(name)
                && !existingForeignKeys[name].Any(row => removedColumns.Contains(row.Column)))
            {
                statements.Add("alter table " + table + " drop constraint " + Quote(name) + ";");
            }
        }

        foreach (var foreignKey in desiredForeignKeys.Values)
        {
            if (!existingForeignKeys.TryGetValue(foreignKey.Name, out var oldRows))
            {
                statements.Add("alter table " + table + " add " + ForeignKeyDefinition(foreignKey) + ";");
                continue;
            }

            var oldPairs = oldRows.Select(row => new ForeignKeyColumnPair(row.Column, row.RefColumn)).ToList();
            var oldTarget = oldRows[0].RefTable;
            if (!oldPairs.SequenceEqual(foreignKey.Pairs)
                || !oldTarget.Equals(foreignKey.RefTable, StringComparison.OrdinalIgnoreCase))
            {
                if (!oldRows.Any(row => removedColumns.Contains(row.Column)))
                {
                    statements.Add("alter table " + table + " drop constraint " + Quote(foreignKey.Name) + ";");
                }

                statements.Add("alter table " + table + " add " + ForeignKeyDefinition(foreignKey) + ";");
            }
        }

        var currentCheckMap = currentChecks.ToDictionary(check => check.Name, StringComparer.OrdinalIgnoreCase);
        var desiredCheckMap = draft.Checks
            .Where(check => !string.IsNullOrWhiteSpace(check.Name) && !string.IsNullOrWhiteSpace(check.Expression))
            .ToDictionary(check => check.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var name in currentCheckMap.Keys)
        {
            if (!desiredCheckMap.ContainsKey(name)
                && !currentCheckMap[name].Expression
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Any(token => removedColumns.Contains(token.Trim('(', ')', ',', '"'))))
            {
                statements.Add("alter table " + table + " drop constraint " + Quote(name) + ";");
            }
        }

        foreach (var check in desiredCheckMap.Values)
        {
            if (!currentCheckMap.TryGetValue(check.Name, out var old))
            {
                statements.Add("alter table " + table + " add " + CheckDefinition(check) + ";");
                continue;
            }

            if (!string.Equals(old.Expression.Trim(), check.Expression.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                var referencesRemoved = old.Expression
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Any(token => removedColumns.Contains(token.Trim('(', ')', ',', '"')));
                if (!referencesRemoved)
                {
                    statements.Add("alter table " + table + " drop constraint " + Quote(check.Name) + ";");
                }

                statements.Add("alter table " + table + " add " + CheckDefinition(check) + ";");
            }
        }

        if (!string.IsNullOrWhiteSpace(draft.Tablespace)
            && !draft.Tablespace.Equals(draft.OriginalTablespace, StringComparison.Ordinal))
        {
            statements.Add("alter table " + table + " set tablespace " + Quote(draft.Tablespace) + ";");
        }

        if (!string.IsNullOrWhiteSpace(draft.Owner)
            && !draft.Owner.Equals(draft.OriginalOwner, StringComparison.Ordinal))
        {
            statements.Add("alter table " + table + " owner to " + Quote(draft.Owner) + ";");
        }

        return statements;
    }

    /// <summary>按表名、列名与后缀拼一个建议的对象名。</summary>
    /// <param name="table">表名。</param>
    /// <param name="columns">参与命名的列名。</param>
    /// <param name="suffix">追加后缀。</param>
    /// <returns>拼接后的名称。</returns>
    public static string AutoName(string table, IReadOnlyList<string> columns, string suffix)
    {
        var baseName = table.Length == 0 ? "table" : table;
        if (columns.Count > 0)
        {
            baseName += "_" + string.Join("_", columns);
        }

        return baseName + "_" + suffix;
    }

    /// <summary>给标识符加引号并转义内嵌引号。</summary>
    /// <param name="identifier">待引用的标识符。</param>
    /// <returns>带引号的标识符。</returns>
    public static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    /// <summary>给字符串值加单引号并转义内嵌单引号。</summary>
    /// <param name="value">待转义的字符串。</param>
    /// <returns>带单引号的字面量。</returns>
    public static string Literal(string value) =>
        "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";

    /// <summary>外键约束可选动作清单。</summary>
    public static IReadOnlyList<string> Actions => ForeignKeyActions;

    private static string Qualify(string schema, string name) =>
        string.IsNullOrWhiteSpace(schema) ? Quote(name) : Quote(schema) + "." + Quote(name);

    private static string ColumnDefinition(ColumnDraft column, string providerId)
    {
        var sql = new StringBuilder();
        sql.Append(Quote(column.Name)).Append(' ').Append(column.DataType);
        if (column.IdentityKind.Length > 0)
        {
            sql.Append(' ').Append(IdentityClause(column));
        }
        else if (!string.IsNullOrWhiteSpace(column.DefaultExpression))
        {
            sql.Append(" default ").Append(column.DefaultExpression.Trim());
        }

        if (column.NotNull)
        {
            sql.Append(" not null");
        }

        return sql.ToString();
    }

    private static string IdentityClause(ColumnDraft column)
    {
        var sql = new StringBuilder();
        sql.Append("generated ").Append(column.IdentityKind == "ALWAYS" ? "always" : "by default")
            .Append(" as identity");
        var options = new List<string>();
        if (!string.IsNullOrWhiteSpace(column.IdentityStart))
        {
            options.Add("start with " + column.IdentityStart.Trim());
        }

        if (!string.IsNullOrWhiteSpace(column.IdentityIncrement))
        {
            options.Add("increment by " + column.IdentityIncrement.Trim());
        }

        if (!string.IsNullOrWhiteSpace(column.IdentityMin))
        {
            options.Add("minvalue " + column.IdentityMin.Trim());
        }

        if (!string.IsNullOrWhiteSpace(column.IdentityMax))
        {
            options.Add("maxvalue " + column.IdentityMax.Trim());
        }

        if (!string.IsNullOrWhiteSpace(column.IdentityCache))
        {
            options.Add("cache " + column.IdentityCache.Trim());
        }

        if (column.IdentityCycle)
        {
            options.Add("cycle");
        }

        if (options.Count > 0)
        {
            sql.Append(" (").Append(string.Join(" ", options)).Append(')');
        }

        return sql.ToString();
    }

    private static string ConstraintDefinition(KeyDraft key)
    {
        var name = string.IsNullOrWhiteSpace(key.Name)
            ? string.Empty
            : "constraint " + Quote(key.Name) + " ";
        var kind = key.Primary ? "primary key" : "unique";
        var sql = name + kind + " (" + string.Join(", ", key.Columns.Select(Quote)) + ")";
        if (key.Deferrable)
        {
            sql += " deferrable";
            if (key.InitiallyDeferred)
            {
                sql += " initially deferred";
            }
        }

        return sql;
    }

    private static string ForeignKeyDefinition(ForeignKeyDraft foreignKey)
    {
        var name = string.IsNullOrWhiteSpace(foreignKey.Name)
            ? string.Empty
            : "constraint " + Quote(foreignKey.Name) + " ";
        var columns = string.Join(", ", foreignKey.Pairs.Select(pair => Quote(pair.Column)));
        var refColumns = string.Join(", ", foreignKey.Pairs.Select(pair => Quote(pair.RefColumn)));
        var sql = name + "foreign key (" + columns + ") references "
                  + Qualify(foreignKey.RefSchema, foreignKey.RefTable) + " (" + refColumns + ")";
        if (!foreignKey.OnDelete.Equals("NO ACTION", StringComparison.OrdinalIgnoreCase))
        {
            sql += " on delete " + foreignKey.OnDelete.ToLowerInvariant();
        }

        if (!foreignKey.OnUpdate.Equals("NO ACTION", StringComparison.OrdinalIgnoreCase))
        {
            sql += " on update " + foreignKey.OnUpdate.ToLowerInvariant();
        }

        return sql;
    }

    private static string CheckDefinition(CheckDraft check)
    {
        var name = string.IsNullOrWhiteSpace(check.Name)
            ? string.Empty
            : "constraint " + Quote(check.Name) + " ";
        return name + "check (" + check.Expression.Trim() + ")";
    }

    private static string CreateIndex(TableDraft draft, IndexDraft index, string providerId)
    {
        var sql = "create " + (index.Unique ? "unique " : string.Empty) + "index " + Quote(index.Name)
                  + " on " + Qualify(draft.Schema, draft.Name);
        if (providerId.Equals("postgres", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(index.Method))
        {
            sql += " using " + index.Method.Trim().ToLowerInvariant();
        }

        sql += " (" + string.Join(", ", index.Columns.Select(Quote)) + ")";
        if (!string.IsNullOrWhiteSpace(index.Where))
        {
            sql += " where " + index.Where.Trim();
        }

        return sql + ";";
    }

    private static bool SameColumns(IReadOnlyList<string>? left, IReadOnlyList<string>? right)
    {
        if (left is null || right is null)
        {
            return left is null && right is null;
        }

        return left.SequenceEqual(right, StringComparer.OrdinalIgnoreCase);
    }
}
