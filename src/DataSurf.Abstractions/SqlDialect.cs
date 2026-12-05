namespace DataSurf.Abstractions;

/// <summary>
/// 方言差异的出口：标识符引号、分页语句、截断语句。
/// 桌面层只认这个接口，不再自己拼双引号或 limit。
/// </summary>
public interface ISqlDialect
{
    string Id { get; }

    string Quote(string identifier);

    /// <summary>在给定的 select 主体后补分页；主体不带分号。</summary>
    string Page(string body, int limit, int offset);

    string Truncate(string qualifiedTable);
}

/// <summary>ANSI/PG/SQLite 共用：双引号标识符，limit 后置 offset。</summary>
public class AnsiSqlDialect : ISqlDialect
{
    public virtual string Id => "ansi";

    public virtual string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    public virtual string Page(string body, int limit, int offset) =>
        body + " limit " + Math.Max(0, limit) + (offset > 0 ? " offset " + offset : string.Empty);

    public virtual string Truncate(string qualifiedTable) => "truncate table " + qualifiedTable + ";";
}

/// <summary>SQLite：双引号标识符，没有 truncate，清空用 delete。</summary>
public sealed class SqliteSqlDialect : AnsiSqlDialect
{
    public override string Id => "sqlite";

    public override string Truncate(string qualifiedTable) => "delete from " + qualifiedTable + ";";
}

/// <summary>MySQL/MariaDB：反引号，limit 后置 offset。</summary>
public sealed class MySqlDialect : ISqlDialect
{
    public string Id => "mysql";

    public string Quote(string identifier) =>
        "`" + identifier.Replace("`", "``", StringComparison.Ordinal) + "`";

    public string Page(string body, int limit, int offset) =>
        body + " limit " + Math.Max(0, limit) + (offset > 0 ? " offset " + offset : string.Empty);

    public string Truncate(string qualifiedTable) => "truncate table " + qualifiedTable + ";";
}

/// <summary>SQL Server：方括号，offset/fetch 必须带 order by，调用方负责保证有排序。</summary>
public sealed class SqlServerDialect : ISqlDialect
{
    public string Id => "sqlserver";

    public string Quote(string identifier) =>
        "[" + identifier.Replace("]", "]]", StringComparison.Ordinal) + "]";

    public string Page(string body, int limit, int offset) =>
        body + " offset " + Math.Max(0, offset) + " rows fetch next " + Math.Max(1, limit) + " rows only";

    public string Truncate(string qualifiedTable) => "truncate table " + qualifiedTable + ";";
}

/// <summary>按 provider id 选择方言；未知 provider 退回 ANSI，不假装支持。</summary>
public static class SqlDialects
{
    public static ISqlDialect For(string providerId) => providerId?.ToLowerInvariant() switch
    {
        "sqlite" => new SqliteSqlDialect(),
        "mysql" or "mariadb" => new MySqlDialect(),
        "sqlserver" or "mssql" => new SqlServerDialect(),
        _ => new AnsiSqlDialect(),
    };
}
