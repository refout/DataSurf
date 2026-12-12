using System.Data.Common;
using System.Net.Sockets;
using DataSurf.Abstractions;
using DataSurf.Providers.Sql.Common;
using Npgsql;

namespace DataSurf.Providers.Postgres;

/// <summary>PostgreSQL 的 provider 入口；目录与对象定义查询集中在本文件，Desktop 层不出现 PG 方言 SQL。</summary>
public sealed partial class PostgresProviderFactory : RelationalProviderFactory
{
    /// <summary>PostgreSQL provider 的静态描述：标识、显示名与已声明的能力位。</summary>
    public static readonly ProviderDescriptor PostgresDescriptor = new(
        "postgres",
        "PostgreSQL",
        Capabilities.Query | Capabilities.Metadata | Capabilities.SchemaBrowse |
        Capabilities.Transactions | Capabilities.ServerEnforcedReadOnly |
        Capabilities.Metrics | Capabilities.SqlFacts | Capabilities.SchemaEdit | Capabilities.BulkWrite |
        Capabilities.SampleValues | Capabilities.SessionMonitor);

    /// <inheritdoc />
    public override ProviderDescriptor Descriptor => PostgresDescriptor;

    /// <inheritdoc />
    protected override DbConnection CreateConnection(string connectionString) =>
        new NpgsqlConnection(connectionString);

    /// <summary>把 TLS 选项与超时并进连接串；证书文件缺失当场报，不等到握手才失败。</summary>
    internal static string BuildConnectionString(ConnectionProfile profile)
    {
        var builder = new NpgsqlConnectionStringBuilder(profile.ConnectionString);
        if (profile.Tls is { } tls)
        {
            builder.SslMode = tls.Mode switch
            {
                TlsMode.Disable => SslMode.Disable,
                TlsMode.Require => SslMode.Require,
                TlsMode.VerifyCA => SslMode.VerifyCA,
                TlsMode.VerifyFull => SslMode.VerifyFull,
                _ => SslMode.Prefer,
            };

            if (tls.RootCertificate is { Length: > 0 } root)
            {
                RequireFile(root, "根证书");
                builder.RootCertificate = root;
            }

            if (tls.ClientCertificate is { Length: > 0 } clientCertificate)
            {
                RequireFile(clientCertificate, "客户端证书");
                builder.SslCertificate = clientCertificate;
            }

            if (tls.ClientKey is { Length: > 0 } clientKey)
            {
                RequireFile(clientKey, "客户端私钥");
                builder.SslKey = clientKey;
            }
        }

        if (profile.ConnectTimeoutSeconds is { } connectTimeout and > 0)
        {
            builder.Timeout = connectTimeout;
        }

        return builder.ConnectionString;
    }

    /// <inheritdoc />
    protected override DbConnection CreateConnection(ConnectionProfile profile) =>
        new NpgsqlConnection(BuildConnectionString(profile));

    private static void RequireFile(string path, string what)
    {
        if (!File.Exists(path))
        {
            throw new ProviderException(ProviderErrorKind.Authentication, what + "文件不存在：" + path);
        }
    }

    /// <inheritdoc />
    protected override IDbSession CreateSession(DbConnection connection, bool readOnly) =>
        new PostgresSession((NpgsqlConnection)connection, readOnly);

    /// <inheritdoc />
    protected override async Task EnforceReadOnlyAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "set default_transaction_read_only = on";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <inheritdoc />
    protected override ProviderException TranslateOpen(DbException exception) =>
        exception is NpgsqlException { InnerException: TimeoutException }
            ? new ProviderException(ProviderErrorKind.Unreachable, "连接超时，检查地址与网络", exception)
            : exception is PostgresException pg
                ? PostgresSession.MapError(pg)
                : new ProviderException(ProviderErrorKind.Unreachable, exception.Message, exception);

    /// <summary>完全校验失败时换成可执行的提示，不提供“忽略证书”。</summary>
    protected override ProviderException TranslateOpen(DbException exception, ConnectionProfile profile) =>
        profile.Tls is { Mode: TlsMode.VerifyCA or TlsMode.VerifyFull } tlsMode
            ? TlsFailureHint.Explain(tlsMode.Mode, exception.Message, exception) ?? TranslateOpen(exception)
            : TranslateOpen(exception);
}

/// <summary>目录行到列元数据的映射；静态纯函数，契约测试不连库即可喂行核对。</summary>
internal static class PostgresCatalogMap
{
    public static ColumnInfo Column(DbDataReader reader, bool includeGenerated)
    {
        bool? isGenerated = null;
        GeneratedColumnKind? generatedKind = null;
        if (includeGenerated)
        {
            (isGenerated, generatedKind) = MapGenerated(reader.IsDBNull(8) ? null : reader.GetString(8));
        }

        return new ColumnInfo(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetBoolean(2),
            reader.GetInt32(3),
            reader.GetBoolean(4),
            reader.GetBoolean(5),
            reader.IsDBNull(6) ? null : reader.GetString(6),
            reader.IsDBNull(7) ? null : reader.GetString(7),
            isGenerated,
            generatedKind);
    }

    /// <summary>
    /// <c>pg_attribute.attgenerated</c>：<c>'s'</c> 为 stored generated column，空串为普通列。
    /// PostgreSQL 的生成列只有 stored 一种口径，没有 virtual；目录缺值时回未知，不压成 false。
    /// </summary>
    /// <param name="attgenerated">目录读取的生成标记；缺列或为 DBNull 时传 null。</param>
    /// <returns>生成列状态与存储口径；无法判定时两者均为 null。</returns>
    internal static (bool? IsGenerated, GeneratedColumnKind? GeneratedKind) MapGenerated(string? attgenerated)
    {
        if (attgenerated is null)
        {
            return (null, null);
        }

        return attgenerated == "s" ? (true, GeneratedColumnKind.Stored) : (false, null);
    }
}

internal sealed partial class PostgresSession : RelationalSession
{
    private const string ContainersSql = """
        select nspname
        from pg_namespace
        where nspname not in ('pg_catalog', 'information_schema', 'pg_toast')
          and nspname not like 'pg_temp%'
        order by nspname
        """;

    private const string ObjectsSql = """
        select distinct schema_name, object_name, kind
        from (
            select n.nspname as schema_name,
                   c.relname as object_name,
                   case c.relkind
                       when 'v' then 'view'
                       when 'm' then 'view'
                       when 'S' then 'sequence'
                       else 'table'
                   end as kind
            from pg_class c
            join pg_namespace n on n.oid = c.relnamespace
            where n.nspname = @schema
              and c.relkind in ('r', 'p', 'v', 'm', 'S')
            union all
            select n.nspname,
                   p.proname,
                   case p.prokind when 'p' then 'procedure' else 'function' end
            from pg_proc p
            join pg_namespace n on n.oid = p.pronamespace
            where n.nspname = @schema
              and p.prokind in ('f', 'p')
            union all
            select n.nspname,
                   t.tgname,
                   'trigger'
            from pg_trigger t
            join pg_class c on c.oid = t.tgrelid
            join pg_namespace n on n.oid = c.relnamespace
            where n.nspname = @schema
              and not t.tgisinternal
            union all
            select n.nspname,
                   t.typname,
                   case when t.typtype = 'd' then 'domain' else 'type' end
            from pg_type t
            join pg_namespace n on n.oid = t.typnamespace
            left join pg_class c on c.oid = t.typrelid
            where n.nspname = @schema
              and (
                  t.typtype in ('e', 'd', 'r')
                  or (t.typtype = 'c' and c.relkind = 'c')
              )
              and t.typname not like '\\_%'
        ) objects
        order by kind, object_name
        """;

    // attgenerated 自 PostgreSQL 12 起存在；老版本缺该列会报 42703，会话层降级到 ColumnsSqlLegacy。
    private const string ColumnsSql = """
        select c.column_name,
               case
                   when c.character_maximum_length is not null
                       then c.data_type || '(' || c.character_maximum_length || ')'
                   when c.data_type = 'numeric' and c.numeric_precision is not null
                       then c.data_type || '(' || c.numeric_precision || ',' || coalesce(c.numeric_scale, 0) || ')'
                   else c.data_type
               end as data_type,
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
               (coalesce(c.is_identity, 'NO') = 'YES' or coalesce(c.column_default, '') like 'nextval%') as is_identity,
               col_description((quote_ident(c.table_schema) || '.' || quote_ident(c.table_name))::regclass, c.ordinal_position) as comment,
               c.column_default,
               att.attgenerated::text
        from information_schema.columns c
        join pg_namespace n on n.nspname = c.table_schema
        join pg_class cl on cl.relname = c.table_name and cl.relnamespace = n.oid
        join pg_attribute att on att.attrelid = cl.oid and att.attnum = c.ordinal_position
        where c.table_schema = @schema and c.table_name = @table
        order by c.ordinal_position
        """;

    /// <summary>PostgreSQL 12 之前没有 <c>pg_attribute.attgenerated</c>；降级查询不读该列，生成状态回未知。</summary>
    private const string ColumnsSqlLegacy = """
        select c.column_name,
               case
                   when c.character_maximum_length is not null
                       then c.data_type || '(' || c.character_maximum_length || ')'
                   when c.data_type = 'numeric' and c.numeric_precision is not null
                       then c.data_type || '(' || c.numeric_precision || ',' || coalesce(c.numeric_scale, 0) || ')'
                   else c.data_type
               end as data_type,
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
               (coalesce(c.is_identity, 'NO') = 'YES' or coalesce(c.column_default, '') like 'nextval%') as is_identity,
               col_description((quote_ident(c.table_schema) || '.' || quote_ident(c.table_name))::regclass, c.ordinal_position) as comment,
               c.column_default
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
            result.Add(new DbObject(schema, name, kind.ToLowerInvariant()));
        }

        return result;
    }

    protected override async Task<IReadOnlyList<ColumnInfo>> LoadColumnsAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken)
    {
        try
        {
            return await ReadColumnsAsync(ColumnsSql, includeGenerated: true, container, objectName, cancellationToken);
        }
        catch (PostgresException ex) when (ex.SqlState == "42703")
        {
            // attgenerated 是 PostgreSQL 12 才加入的目录列；老版本报 undefined_column，
            // 降级走旧查询：生成状态一律未知（null），不按普通列冒充 false。
            return await ReadColumnsAsync(ColumnsSqlLegacy, includeGenerated: false, container, objectName, cancellationToken);
        }
    }

    private async Task<IReadOnlyList<ColumnInfo>> ReadColumnsAsync(
        string sql,
        bool includeGenerated,
        string container,
        string objectName,
        CancellationToken cancellationToken)
    {
        var result = new List<ColumnInfo>();
        await using var command = Connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "schema", container);
        AddParameter(command, "table", objectName);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(PostgresCatalogMap.Column(reader, includeGenerated));
        }

        return result;
    }

    /// <summary>
    /// 视图与物化视图取服务器原文；表没有等价函数，用列元数据生成可读摘要（会标注是生成的）。
    /// </summary>
    /// <summary>外键：复合键按列拆开，同名同序的外键在界面上归成一组。</summary>
    protected override async Task<IReadOnlyList<ForeignKeyInfo>> LoadForeignKeysAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken)
    {
        var result = new List<ForeignKeyInfo>();
        await using var command = Connection.CreateCommand();
        command.CommandText = """
            select con.conname,
                   att.attname,
                   fn.nspname,
                   fcl.relname,
                   fatt.attname
            from pg_constraint con
            join pg_class cl on cl.oid = con.conrelid
            join pg_namespace n on n.oid = cl.relnamespace
            join pg_class fcl on fcl.oid = con.confrelid
            join pg_namespace fn on fn.oid = fcl.relnamespace
            join lateral unnest(con.conkey, con.confkey) as k(attnum, fattnum) on true
            join pg_attribute att on att.attrelid = con.conrelid and att.attnum = k.attnum
            join pg_attribute fatt on fatt.attrelid = con.confrelid and fatt.attnum = k.fattnum
            where con.contype = 'f'
              and n.nspname = @schema
              and cl.relname = @name
            order by con.conname, att.attnum
            """;
        AddParameter(command, "schema", container);
        AddParameter(command, "name", objectName);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(new ForeignKeyInfo(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4)));
        }

        return result;
    }

    /// <summary>索引：复合索引按列拆开，按索引名聚回一条。</summary>
    protected override async Task<IReadOnlyList<IndexInfo>> LoadIndexesAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken)
    {
        var rows = new List<(string Name, bool Unique, bool Primary, string Column)>();
        await using var command = Connection.CreateCommand();
        command.CommandText = """
            select i.relname,
                   ix.indisunique,
                   ix.indisprimary,
                   a.attname
            from pg_index ix
            join pg_class i on i.oid = ix.indexrelid
            join pg_class t on t.oid = ix.indrelid
            join pg_namespace n on n.oid = t.relnamespace
            join lateral unnest(ix.indkey) with ordinality as k(attnum, ord) on true
            join pg_attribute a on a.attrelid = t.oid and a.attnum = k.attnum
            where n.nspname = @schema
              and t.relname = @name
            order by i.relname, k.ord
            """;
        AddParameter(command, "schema", container);
        AddParameter(command, "name", objectName);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add((reader.GetString(0), reader.GetBoolean(1), reader.GetBoolean(2), reader.GetString(3)));
        }

        return rows
            .GroupBy(static row => row.Name, StringComparer.Ordinal)
            .Select(group => new IndexInfo(
                group.Key,
                group.Select(static row => row.Column).ToArray(),
                group.First().Unique,
                group.First().Primary))
            .ToArray();
    }

    protected override async Task<string?> LoadDefinitionAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken)
    {
        await using (var command = Connection.CreateCommand())
        {
            command.CommandText = """
                select pg_get_viewdef(c.oid, true)
                from pg_class c
                join pg_namespace n on n.oid = c.relnamespace
                where n.nspname = @schema
                  and c.relname = @name
                  and c.relkind in ('v', 'm')
                """;
            AddParameter(command, "schema", container);
            AddParameter(command, "name", objectName);
            if (await command.ExecuteScalarAsync(cancellationToken) is string view)
            {
                return "create or replace view " + Quote(container) + "." + Quote(objectName) + " as\n" + view.Trim();
            }
        }

        await using (var command = Connection.CreateCommand())
        {
            command.CommandText = """
                select pg_get_triggerdef(t.oid, true)
                from pg_trigger t
                join pg_class c on c.oid = t.tgrelid
                join pg_namespace n on n.oid = c.relnamespace
                where n.nspname = @schema
                  and t.tgname = @name
                  and not t.tgisinternal
                """;
            AddParameter(command, "schema", container);
            AddParameter(command, "name", objectName);
            if (await command.ExecuteScalarAsync(cancellationToken) is string trigger)
            {
                return trigger;
            }
        }

        if (await LoadTypeDefinitionAsync(container, objectName, cancellationToken) is { } typeDefinition)
        {
            return typeDefinition;
        }

        var columns = await LoadColumnsAsync(container, objectName, cancellationToken);
        if (columns.Count == 0)
        {
            return null;
        }

        var keys = columns.Where(static column => column.IsPrimaryKey).Select(static column => Quote(column.Name)).ToArray();
        var lines = columns.Select(static column =>
        {
            var line = "    " + Quote(column.Name) + " " + column.TypeName;
            if (column.IsIdentity)
            {
                line += " generated by default as identity";
            }

            if (!column.Nullable)
            {
                line += " not null";
            }

            return line;
        }).ToList();
        if (keys.Length > 0)
        {
            lines.Add("    primary key (" + string.Join(", ", keys) + ")");
        }

        return "-- 由列元数据生成，非服务器原始 DDL\ncreate table " + Quote(container) + "." + Quote(objectName) + " (\n"
            + string.Join(",\n", lines) + "\n);";
    }

    /// <summary>枚举、域、复合类型和范围类型的服务器定义；界面编辑器和对象详情共用。</summary>
    private async Task<string?> LoadTypeDefinitionAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken)
    {
        await using var command = Connection.CreateCommand();
        command.CommandText = """
            select t.typtype::text,
                   format_type(t.typbasetype, t.typtypmod),
                   t.typnotnull,
                   t.typdefault,
                   obj_description(t.oid, 'pg_type'),
                   (
                       select string_agg(quote_literal(e.enumlabel), ', ' order by e.enumsortorder)
                       from pg_enum e
                       where e.enumtypid = t.oid
                   ),
                   (
                       select string_agg(
                                  quote_ident(a.attname) || ' ' || format_type(a.atttypid, a.atttypmod),
                                  ', ' order by a.attnum)
                       from pg_attribute a
                       where a.attrelid = t.typrelid and a.attnum > 0 and not a.attisdropped
                   ),
                   (select format_type(r.rngsubtype, null) from pg_range r where r.rngtypid = t.oid),
                   (
                       select string_agg(
                                  '    constraint ' || quote_ident(con.conname) || ' ' ||
                                  pg_get_constraintdef(con.oid, true),
                                  E'\n' order by con.conname)
                       from pg_constraint con
                       where con.contypid = t.oid
                   )
            from pg_type t
            join pg_namespace n on n.oid = t.typnamespace
            left join pg_class c on c.oid = t.typrelid
            where n.nspname = @schema
              and t.typname = @name
              and (
                  t.typtype in ('e', 'd', 'r')
                  or (t.typtype = 'c' and c.relkind = 'c')
              )
            """;
        AddParameter(command, "schema", container);
        AddParameter(command, "name", objectName);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var kind = reader.GetString(0);
        var fullName = Quote(container) + "." + Quote(objectName);
        var comment = reader.IsDBNull(4) ? null : reader.GetString(4);
        var ddl = kind switch
        {
            "e" => "create type " + fullName + " as enum ("
                   + (reader.IsDBNull(5) ? string.Empty : reader.GetString(5)) + ");",
            "d" => BuildDomain(fullName, reader),
            "c" => "create type " + fullName + " as (\n    "
                   + (reader.IsDBNull(6) ? string.Empty : reader.GetString(6)) + "\n);",
            "r" => "create type " + fullName + " as range (subtype = "
                   + (reader.IsDBNull(7) ? "text" : reader.GetString(7)) + ");",
            _ => string.Empty,
        };
        if (ddl.Length == 0)
        {
            return null;
        }

        if (!string.IsNullOrEmpty(comment))
        {
            ddl += "\n\ncomment on " + (kind == "d" ? "domain " : "type ") + fullName
                   + " is " + QuoteLiteral(comment) + ";";
        }

        return ddl;

        static string BuildDomain(string fullName, System.Data.Common.DbDataReader reader)
        {
            var ddl = "create domain " + fullName + " as " + reader.GetString(1);
            if (!reader.IsDBNull(3))
            {
                ddl += " default " + reader.GetString(3);
            }

            if (reader.GetBoolean(2))
            {
                ddl += " not null";
            }

            if (!reader.IsDBNull(8))
            {
                ddl += "\n" + reader.GetString(8);
            }

            return ddl + ";";
        }
    }

    private static string QuoteLiteral(string value) =>
        "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";

    private static string Quote(string identifier) => '"' + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + '"';

    /// <summary>
    /// 统计采样：行数取自 pg_class.reltuples，列基数与高频值取自 pg_stats，
    /// 都是现成统计信息，不触发全表扫描。统计缺失时只给结构，不给取值。
    /// </summary>
    protected override async Task<TableSample?> LoadSampleAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken)
    {
        var columns = await LoadColumnsAsync(container, objectName, cancellationToken);
        if (columns.Count == 0)
        {
            return null;
        }

        double? rowEstimate = null;
        DateTimeOffset? analyzedAt = null;
        await using (var command = Connection.CreateCommand())
        {
            command.CommandText = """
                select c.reltuples::float8,
                       st.last_analyze,
                       st.last_autoanalyze
                from pg_class c
                join pg_namespace n on n.oid = c.relnamespace
                left join pg_stat_user_tables st on st.relid = c.oid
                where n.nspname = @schema
                  and c.relname = @table
                """;
            AddParameter(command, "schema", container);
            AddParameter(command, "table", objectName);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                if (!reader.IsDBNull(0) && reader.GetDouble(0) >= 0)
                {
                    rowEstimate = reader.GetDouble(0);
                }

                var last = reader.IsDBNull(1) ? (DateTime?)null : reader.GetDateTime(1);
                var auto = reader.IsDBNull(2) ? (DateTime?)null : reader.GetDateTime(2);
                var stamp = new[] { last, auto }.Where(static value => value.HasValue).Max();
                if (stamp is { } value)
                {
                    analyzedAt = new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Local));
                }
            }
        }

        var stats = new Dictionary<string, (double? NullFraction, double? Distinct, string? Values, string? Bounds)>(StringComparer.Ordinal);
        await using (var command = Connection.CreateCommand())
        {
            command.CommandText = """
                select s.attname,
                       s.null_frac::float8,
                       s.n_distinct::float8,
                       s.most_common_vals::text,
                       s.histogram_bounds::text
                from pg_stats s
                where s.schemaname = @schema
                  and s.tablename = @table
                """;
            AddParameter(command, "schema", container);
            AddParameter(command, "table", objectName);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                stats[reader.GetString(0)] = (
                    reader.IsDBNull(1) ? null : reader.GetDouble(1),
                    reader.IsDBNull(2) ? null : reader.GetDouble(2),
                    reader.IsDBNull(3) ? null : reader.GetString(3),
                    reader.IsDBNull(4) ? null : reader.GetString(4));
            }
        }

        var samples = new List<ColumnSample>(columns.Count);
        foreach (var column in columns)
        {
            if (!stats.TryGetValue(column.Name, out var stat))
            {
                samples.Add(new ColumnSample(column.Name, column.TypeName, null, null, null, null, Array.Empty<string>()));
                continue;
            }

            var bounds = ParsePgArray(stat.Bounds);
            var values = ParsePgArray(stat.Values).Take(5).ToArray();
            var distinct = stat.Distinct;
            if (distinct is < 0 && rowEstimate is { } total)
            {
                distinct = Math.Round(-distinct.Value * total, 0);
            }

            samples.Add(new ColumnSample(
                column.Name,
                column.TypeName,
                stat.NullFraction,
                distinct,
                bounds.Count > 0 ? bounds[0] : null,
                bounds.Count > 1 ? bounds[^1] : null,
                values));
        }

        return new TableSample(
            container,
            objectName,
            rowEstimate,
            analyzedAt ?? DateTimeOffset.Now,
            stats.Count > 0,
            samples);
    }

    /// <summary>解析 PostgreSQL 数组字面量（{a,"b,c",NULL}），只处理这一层需要的形态。</summary>
    internal static IReadOnlyList<string> ParsePgArray(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text[0] != '{')
        {
            return Array.Empty<string>();
        }

        var result = new List<string>();
        var buffer = new System.Text.StringBuilder();
        var quoted = false;
        for (var i = 1; i < text.Length; i++)
        {
            var ch = text[i];
            if (quoted)
            {
                if (ch == '\\' && i + 1 < text.Length)
                {
                    buffer.Append(text[++i]);
                }
                else if (ch == '"')
                {
                    quoted = false;
                }
                else
                {
                    buffer.Append(ch);
                }

                continue;
            }

            switch (ch)
            {
                case '"':
                    quoted = true;
                    break;
                case ',':
                case '}':
                    if (buffer.Length > 0)
                    {
                        var value = buffer.ToString();
                        if (!string.Equals(value, "NULL", StringComparison.Ordinal))
                        {
                            result.Add(value);
                        }

                        buffer.Clear();
                    }

                    if (ch == '}')
                    {
                        return result;
                    }

                    break;
                default:
                    buffer.Append(ch);
                    break;
            }
        }

        return result;
    }


    protected override ProviderException Translate(DbException exception) =>
        exception is PostgresException pg
            ? MapError(pg)
            : exception is NpgsqlException { InnerException: IOException or TimeoutException or SocketException }
                ? new ProviderException(
                    ProviderErrorKind.Unreachable,
                    "连接已断开，检查网络或服务器是否仍在运行",
                    exception)
                : new ProviderException(ProviderErrorKind.Unknown, exception.Message, exception);

    internal static ProviderException MapError(PostgresException exception) =>
        exception.SqlState switch
        {
            "28P01" or "28000" => new ProviderException(ProviderErrorKind.Authentication, exception.MessageText, exception),
            "42501" => new ProviderException(ProviderErrorKind.Permission, exception.MessageText, exception),
            "42601" or "42P01" or "42703" => new ProviderException(ProviderErrorKind.Syntax, exception.MessageText, exception),
            // 3D000 invalid_catalog_name：指定的库不存在，归对象不存在类。
            "3D000" => new ProviderException(ProviderErrorKind.Syntax, exception.MessageText, exception),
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
