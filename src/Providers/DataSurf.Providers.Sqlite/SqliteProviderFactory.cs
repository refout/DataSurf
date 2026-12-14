using System.Data.Common;
using DataSurf.Abstractions;
using DataSurf.Providers.Sql.Common;
using Microsoft.Data.Sqlite;

namespace DataSurf.Providers.Sqlite;

/// <summary>SQLite 的 provider 入口；复用关系型公共骨架，本地文件连接直接打开。</summary>
public sealed class SqliteProviderFactory : RelationalProviderFactory
{
    /// <summary>SQLite provider 的静态描述：标识、显示名与已声明的能力位。</summary>
    public static readonly ProviderDescriptor SqliteDescriptor = new(
        "sqlite",
        "SQLite",
        Capabilities.Query | Capabilities.Metadata | Capabilities.SchemaBrowse |
        Capabilities.Transactions | Capabilities.ServerEnforcedReadOnly | Capabilities.SqlFacts | Capabilities.SchemaEdit | Capabilities.BulkWrite);

    /// <inheritdoc />
    public override ProviderDescriptor Descriptor => SqliteDescriptor;

    /// <inheritdoc />
    protected override DbConnection CreateConnection(string connectionString) =>
        new SqliteConnection(connectionString);

    /// <inheritdoc />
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

    /// <inheritdoc />
    protected override ProviderException TranslateOpen(DbException exception) =>
        exception is SqliteException { SqliteErrorCode: 8 }
            ? new ProviderException(ProviderErrorKind.ReadOnlyViolation, "当前会话是只读的，数据库拒绝了写入", exception)
            : new ProviderException(ProviderErrorKind.Unreachable, exception.Message, exception);
}

/// <summary>table_xinfo 目录行到列元数据的映射；静态纯函数，契约测试不连库即可喂行核对。</summary>
public static class SqliteCatalogMap
{
    /// <summary>
    /// <c>pragma table_xinfo</c> 的 hidden 取值：0 普通列，1 内部隐藏虚拟列（不是生成列），
    /// 2 虚拟生成列（VIRTUAL），3 存储生成列（STORED）。1 不能误判成生成列。
    /// </summary>
    /// <param name="hidden">目录读取的 hidden 整数。</param>
    /// <returns>生成列状态与存储口径；普通列与隐藏内部列均确定不是生成列。</returns>
    public static (bool? IsGenerated, GeneratedColumnKind? GeneratedKind) MapHidden(int hidden) => hidden switch
    {
        2 => (true, GeneratedColumnKind.Virtual),
        3 => (true, GeneratedColumnKind.Stored),
        _ => (false, null),
    };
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
        // table_xinfo 比 table_info 多一列 hidden：生成列与内部隐藏虚拟列都靠它区分。
        command.CommandText = "pragma table_xinfo(" + Quote(objectName) + ")";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var (isGenerated, generatedKind) = SqliteCatalogMap.MapHidden(reader.GetInt32(6));
            result.Add(new ColumnInfo(
                reader.GetString(1),
                reader.GetString(2),
                reader.GetInt32(3) == 0,
                reader.GetInt32(0),
                reader.GetInt32(5) > 0,
                false,
                null,
                null,
                isGenerated,
                generatedKind));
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
                // 9（SQLITE_INTERRUPT）：命令被取消令牌中断，按取消上报，不落到未知错误。
                9 => new ProviderException(ProviderErrorKind.Cancelled, exception.Message, exception),
                _ => new ProviderException(ProviderErrorKind.Unknown, exception.Message, exception)
            }
            : new ProviderException(ProviderErrorKind.Unknown, exception.Message, exception);

    private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
