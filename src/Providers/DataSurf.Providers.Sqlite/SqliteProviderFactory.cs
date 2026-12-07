using System.Data.Common;
using DataSurf.Abstractions;
using DataSurf.Providers.Sql.Common;
using Microsoft.Data.Sqlite;

namespace DataSurf.Providers.Sqlite;

/// <summary>SQLite 的 provider 入口；复用关系型公共骨架，本地文件连接直接打开。</summary>
public sealed class SqliteProviderFactory : RelationalProviderFactory
{
    public static readonly ProviderDescriptor SqliteDescriptor = new(
        "sqlite",
        "SQLite",
        Capabilities.Query | Capabilities.Metadata | Capabilities.SchemaBrowse |
        Capabilities.Transactions | Capabilities.ServerEnforcedReadOnly | Capabilities.SqlFacts | Capabilities.SchemaEdit | Capabilities.BulkWrite);

    public override ProviderDescriptor Descriptor => SqliteDescriptor;

    protected override DbConnection CreateConnection(string connectionString) =>
        new SqliteConnection(connectionString);

    protected override IDbSession CreateSession(DbConnection connection, bool readOnly) =>
        new SqliteSession((SqliteConnection)connection, readOnly);

    /// <summary>
    /// 执行 <c>pragma query_only = on</c>，在会话侧禁止写入；只读约束由 SQLite 引擎强制执行。
    /// </summary>
    protected override async Task EnforceReadOnlyAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "pragma query_only = on";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    protected override ProviderException TranslateOpen(DbException exception) =>
        exception is SqliteException { SqliteErrorCode: 8 }
            ? new ProviderException(ProviderErrorKind.ReadOnlyViolation, "当前会话是只读的，数据库拒绝了写入", exception)
            : new ProviderException(ProviderErrorKind.Unreachable, exception.Message, exception);
}

internal sealed class SqliteSession : RelationalSession
{
    private const string ObjectsSql = """
        select 'main', name, type
        from sqlite_master
        where type in ('table', 'view') and name not like 'sqlite_%'
        order by name
        """;

    public SqliteSession(SqliteConnection connection, bool readOnly)
        : base(connection, SqliteProviderFactory.SqliteDescriptor, readOnly)
    {
    }

    protected override string PingSql => "select 1";

    protected override string ExplainPrefix => "explain query plan";

    protected override async Task<string?> LoadDefinitionAsync(string container, string objectName, CancellationToken cancellationToken)
    {
        await using var command = Connection.CreateCommand();
        command.CommandText = "select sql from sqlite_master where name = @name";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "name";
        parameter.Value = objectName;
        command.Parameters.Add(parameter);
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result as string;
    }

    protected override Task<IReadOnlyList<ContainerInfo>> LoadContainersAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<ContainerInfo> result = new[] { new ContainerInfo("main", "main") };
        return Task.FromResult(result);
    }

    protected override async Task<IReadOnlyList<DbObject>> LoadObjectsAsync(
        string container,
        CancellationToken cancellationToken)
    {
        var result = new List<DbObject>();
        await using var command = Connection.CreateCommand();
        command.CommandText = ObjectsSql;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var schema = reader.GetString(0);
            var name = reader.GetString(1);
            var kind = reader.GetString(2);
            result.Add(new DbObject(schema, name, kind == "view" ? "view" : "table"));
        }

        return result;
    }

    protected override async Task<IReadOnlyList<ColumnInfo>> LoadColumnsAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken)
    {
        var result = new List<ColumnInfo>();
        await using var command = Connection.CreateCommand();
        command.CommandText = "pragma table_info(" + Quote(objectName) + ")";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(new ColumnInfo(
                reader.GetString(1),
                reader.GetString(2),
                reader.GetInt32(3) == 0,
                reader.GetInt32(0),
                reader.GetInt32(5) > 0,
                false));
        }

        return result;
    }

    /// <summary>SQLite 的外键在 pragma 里：id 相同的多行属于同一条复合外键。</summary>
    protected override async Task<IReadOnlyList<ForeignKeyInfo>> LoadForeignKeysAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken)
    {
        var result = new List<ForeignKeyInfo>();
        await using var command = Connection.CreateCommand();
        command.CommandText = "pragma foreign_key_list(" + Quote(objectName) + ")";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var id = reader.GetInt32(0);
            var refTable = reader.IsDBNull(2) ? string.Empty : reader.GetString(2);
            var column = reader.IsDBNull(3) ? string.Empty : reader.GetString(3);
            var refColumn = reader.IsDBNull(4) ? string.Empty : reader.GetString(4);
            result.Add(new ForeignKeyInfo(
                "fk_" + id,
                column,
                container,
                refTable,
                refColumn));
        }

        return result;
    }

    /// <summary>SQLite 的索引同样在 pragma 里：index_list 给名字和唯一性，index_info 给列。</summary>
    protected override async Task<IReadOnlyList<IndexInfo>> LoadIndexesAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken)
    {
        var result = new List<IndexInfo>();
        var names = new List<(string Name, bool Unique, bool Primary)>();
        await using (var list = Connection.CreateCommand())
        {
            list.CommandText = "pragma index_list(" + Quote(objectName) + ")";
            await using var reader = await list.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var origin = reader.IsDBNull(3) ? string.Empty : reader.GetString(3);
                names.Add((reader.GetString(1), reader.GetInt32(2) > 0, origin == "pk"));
            }
        }

        foreach (var (name, unique, primary) in names)
        {
            var columns = new List<string>();
            await using var info = Connection.CreateCommand();
            info.CommandText = "pragma index_info(" + Quote(name) + ")";
            await using var reader = await info.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (!reader.IsDBNull(2))
                {
                    columns.Add(reader.GetString(2));
                }
            }

            result.Add(new IndexInfo(name, columns, unique, primary));
        }

        return result;
    }

    protected override ProviderException Translate(DbException exception) =>
        exception is SqliteException sqlite
            ? sqlite.SqliteErrorCode switch
            {
                14 => new ProviderException(ProviderErrorKind.Unreachable, exception.Message, exception),
                8 or 1 => new ProviderException(ProviderErrorKind.Syntax, exception.Message, exception),
                19 => new ProviderException(ProviderErrorKind.Constraint, exception.Message, exception),
                5 or 6 => new ProviderException(ProviderErrorKind.Permission, exception.Message, exception),
                _ => new ProviderException(ProviderErrorKind.Unknown, exception.Message, exception)
            }
            : new ProviderException(ProviderErrorKind.Unknown, exception.Message, exception);

    private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}

