using System.Data.Common;
using System.Diagnostics;
using DataSurf.Abstractions;
using DataSurf.Providers.Sql.Common;
using Npgsql;

namespace DataSurf.Providers.Postgres;

public sealed class PostgresProviderFactory : RelationalProviderFactory
{
    public static readonly ProviderDescriptor PostgresDescriptor = new(
        "postgres",
        "PostgreSQL",
        Capabilities.Query | Capabilities.Metadata | Capabilities.SchemaBrowse |
        Capabilities.Transactions | Capabilities.ServerEnforcedReadOnly |
        Capabilities.Metrics | Capabilities.SqlFacts);

    public override ProviderDescriptor Descriptor => PostgresDescriptor;

    protected override DbConnection CreateConnection(string connectionString) =>
        new NpgsqlConnection(connectionString);

    protected override IDbSession CreateSession(DbConnection connection, bool readOnly) =>
        new PostgresSession((NpgsqlConnection)connection, readOnly);

    protected override async Task EnforceReadOnlyAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "set default_transaction_read_only = on";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    protected override ProviderException TranslateOpen(DbException exception) =>
        exception is NpgsqlException { InnerException: TimeoutException }
            ? new ProviderException(ProviderErrorKind.Unreachable, "连接超时，检查地址与网络", exception)
            : exception is PostgresException pg
                ? PostgresSession.MapError(pg)
                : new ProviderException(ProviderErrorKind.Unreachable, exception.Message, exception);
}

internal sealed class PostgresSession : RelationalSession
{
    private const string ContainersSql = """
        select nspname
        from pg_namespace
        where nspname not in ('pg_catalog', 'information_schema', 'pg_toast')
          and nspname not like 'pg_temp%'
        order by nspname
        """;

    private const string ObjectsSql = """
        select table_schema, table_name, table_type
        from information_schema.tables
        where table_schema = @schema
        order by table_name
        """;

    private const string ColumnsSql = """
        select c.column_name,
               c.data_type,
               (coalesce(c.is_nullable, 'YES') = 'YES'),
               c.ordinal_position,
               exists (
                   select 1
                   from information_schema.table_constraints tc
                   join information_schema.key_column_usage k
                     on k.constraint_name = tc.constraint_name
                    and k.constraint_schema = tc.constraint_schema
                   where tc.constraint_type = 'PRIMARY KEY'
                     and tc.table_schema = c.table_schema
                     and tc.table_name = c.table_name
                     and k.column_name = c.column_name
               ) as is_primary_key,
               (coalesce(c.is_identity, 'NO') = 'YES' or coalesce(c.column_default, '') like 'nextval%') as is_identity
        from information_schema.columns c
        where c.table_schema = @schema and c.table_name = @table
        order by c.ordinal_position
        """;

    public PostgresSession(NpgsqlConnection connection, bool readOnly)
        : base(connection, PostgresProviderFactory.PostgresDescriptor, readOnly)
    {
    }

    protected override string PingSql => "select 1";

    protected override async Task<IReadOnlyList<ContainerInfo>> LoadContainersAsync(CancellationToken cancellationToken)
    {
        var result = new List<ContainerInfo>();
        await using var command = Connection.CreateCommand();
        command.CommandText = ContainersSql;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var name = reader.GetString(0);
            result.Add(new ContainerInfo(name, name));
        }

        return result;
    }

    protected override async Task<IReadOnlyList<DbObject>> LoadObjectsAsync(
        string container,
        CancellationToken cancellationToken)
    {
        var result = new List<DbObject>();
        await using var command = Connection.CreateCommand();
        command.CommandText = ObjectsSql;
        AddParameter(command, "schema", container);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var schema = reader.GetString(0);
            var name = reader.GetString(1);
            var kind = reader.GetString(2);
            result.Add(new DbObject(schema, name, kind.Contains("VIEW", StringComparison.Ordinal) ? "view" : "table"));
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
        command.CommandText = ColumnsSql;
        AddParameter(command, "schema", container);
        AddParameter(command, "table", objectName);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(new ColumnInfo(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetBoolean(2),
                reader.GetInt32(3),
                reader.GetBoolean(4),
                reader.GetBoolean(5)));
        }

        return result;
    }

    protected override ProviderException Translate(DbException exception) =>
        exception is PostgresException pg
            ? MapError(pg)
            : new ProviderException(ProviderErrorKind.Unknown, exception.Message, exception);

    internal static ProviderException MapError(PostgresException exception) =>
        exception.SqlState switch
        {
            "28P01" or "28000" => new ProviderException(ProviderErrorKind.Authentication, exception.MessageText, exception),
            "42501" => new ProviderException(ProviderErrorKind.Permission, exception.MessageText, exception),
            "42601" or "42P01" or "42703" => new ProviderException(ProviderErrorKind.Syntax, exception.MessageText, exception),
            "23505" or "23503" or "23502" => new ProviderException(ProviderErrorKind.Constraint, exception.MessageText, exception),
            "57014" => new ProviderException(ProviderErrorKind.Cancelled, exception.MessageText, exception),
            "25006" => new ProviderException(ProviderErrorKind.ReadOnlyViolation, exception.MessageText, exception),
            _ => new ProviderException(ProviderErrorKind.Unknown, exception.MessageText, exception)
        };

    private static void AddParameter(DbCommand command, string name, string value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
