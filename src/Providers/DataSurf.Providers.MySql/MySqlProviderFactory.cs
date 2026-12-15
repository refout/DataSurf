using System.Data.Common;
using System.Globalization;
using System.Net.Sockets;
using DataSurf.Abstractions;
using DataSurf.Providers.Sql.Common;
using MySqlConnector;

namespace DataSurf.Providers.MySql;

/// <summary>
/// MySQL 的 provider 入口。目录查询全部走 information_schema，DDL 优先用
/// show create table 拿服务器原文；Desktop 层不出现任何 MySQL 方言 SQL。
/// </summary>
public sealed class MySqlProviderFactory : RelationalProviderFactory
{
    /// <summary>MySQL provider 的静态描述：标识、显示名与已声明的能力位。</summary>
    public static readonly ProviderDescriptor MySqlDescriptor = new(
        "mysql",
        "MySQL",
        Capabilities.Query | Capabilities.Metadata | Capabilities.SchemaBrowse |
        Capabilities.Transactions | Capabilities.Metrics | Capabilities.SqlFacts |
        Capabilities.SchemaEdit | Capabilities.BulkWrite | Capabilities.SampleValues);

    /// <inheritdoc />
    public override ProviderDescriptor Descriptor => MySqlDescriptor;

    /// <inheritdoc />
    protected override DbConnection CreateConnection(string connectionString) =>
        new MySqlConnection(WithPlaintextAuthFallback(connectionString));

    /// <summary>
    /// MySQL 8 默认使用 caching_sha2_password。明文连接下客户端须先向服务器取 RSA 公钥完成
    /// 密码校验；MySqlConnector 默认拒绝这一步，报 "Authentication method ... failed"。
    /// 仅在 SslMode=None 时开启 AllowPublicKeyRetrieval，走 TLS 的连接串保持原样。
    /// </summary>
    public static string WithPlaintextAuthFallback(string connectionString)
    {
        var builder = new MySqlConnectionStringBuilder(connectionString);
        if (builder.SslMode == MySqlSslMode.None)
        {
            builder.AllowPublicKeyRetrieval = true;
        }

        return builder.ConnectionString;
    }

    /// <summary>TLS 选项与超时并进连接串；证书文件不存在当场报，不等到握手才失败。</summary>
    internal static string BuildConnectionString(ConnectionProfile profile)
    {
        var builder = new MySqlConnectionStringBuilder(profile.ConnectionString);
        if (profile.Tls is { } tls)
        {
            builder.SslMode = tls.Mode switch
            {
                TlsMode.Disable => MySqlSslMode.None,
                TlsMode.Require => MySqlSslMode.Required,
                TlsMode.VerifyCA => MySqlSslMode.VerifyCA,
                TlsMode.VerifyFull => MySqlSslMode.VerifyFull,
                _ => MySqlSslMode.Preferred,
            };

            if (tls.RootCertificate is { Length: > 0 } root)
            {
                RequireFile(root, "根证书");
                builder.SslCa = root;
            }

            if (tls.ClientCertificate is { Length: > 0 } clientCertificate)
            {
                RequireFile(clientCertificate, "客户端证书");
                builder.SslCert = clientCertificate;
            }

            if (tls.ClientKey is { Length: > 0 } clientKey)
            {
                RequireFile(clientKey, "客户端私钥");
                builder.SslKey = clientKey;
            }
        }

        if (builder.SslMode == MySqlSslMode.None)
        {
            builder.AllowPublicKeyRetrieval = true;
        }

        if (profile.ConnectTimeoutSeconds is { } connectTimeout and > 0)
        {
            builder.ConnectionTimeout = (uint)connectTimeout;
        }

        return builder.ConnectionString;
    }

    /// <inheritdoc />
    protected override DbConnection CreateConnection(ConnectionProfile profile) =>
        new MySqlConnection(BuildConnectionString(profile));

    private static void RequireFile(string path, string what)
    {
        if (!File.Exists(path))
        {
            throw new ProviderException(ProviderErrorKind.Authentication, what + "文件不存在：" + path);
        }
    }

    /// <inheritdoc />
    protected override IDbSession CreateSession(DbConnection connection, bool readOnly) =>
        new MySqlSession((MySqlConnection)connection, readOnly);

    /// <summary>
    /// MySQL 没有 PostgreSQL 那种默认只读开关，只能把会话事务设为只读（5.7/8.0 支持）；
    /// 语句失败时如实报错，不假装只读已生效。
    /// </summary>
    protected override async Task EnforceReadOnlyAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "set session transaction read only";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <inheritdoc />
    protected override ProviderException TranslateOpen(DbException exception) =>
        exception is MySqlException { InnerException: TimeoutException or SocketException }
            ? new ProviderException(ProviderErrorKind.Unreachable, "连接超时，检查地址与网络", exception)
            : exception is MySqlException mysql
                ? MySqlSession.MapError(mysql)
                : new ProviderException(ProviderErrorKind.Unreachable, exception.Message, exception);
}

/// <summary>目录查询语句集中在这里，便于契约测试直接断言 SQL 文本。</summary>
public static class MySqlCatalogSql
{
    /// <summary>容器 = schema；系统库不进树。</summary>
    public const string Containers = """
        select schema_name
        from information_schema.schemata
        where schema_name not in ('mysql', 'information_schema', 'performance_schema', 'sys')
        order by schema_name
        """;

    /// <summary>对象目录：表、视图、例程、触发器，按类型与对象名排序。</summary>
    public const string Objects = """
        select schema_name, object_name, kind
        from (
            select table_schema as schema_name,
                   table_name as object_name,
                   case when table_type = 'VIEW' then 'view' else 'table' end as kind
            from information_schema.tables
            where table_schema = @schema
            union all
            select routine_schema, routine_name, lower(routine_type)
            from information_schema.routines
            where routine_schema = @schema
            union all
            select trigger_schema, trigger_name, 'trigger'
            from information_schema.triggers
            where trigger_schema = @schema
        ) objects
        order by kind, object_name
        """;

    /// <summary>列：类型取 column_type 原文（带长度/无符号），主键与自增各一列布尔；extra 原文用于识别生成列。</summary>
    public const string Columns = """
        select c.column_name,
               c.column_type,
               (c.is_nullable = 'YES'),
               c.ordinal_position,
               (c.column_key = 'PRI'),
               (c.extra like '%auto_increment%'),
               nullif(c.column_comment, ''),
               c.column_default,
               c.extra
        from information_schema.columns c
        where c.table_schema = @schema and c.table_name = @table
        order by c.ordinal_position
        """;

    /// <summary>索引：statistics 按列一行，聚合在托管侧做，保留列顺序。</summary>
    public const string Indexes = """
        select index_name,
               column_name,
               (non_unique = 0),
               (index_name = 'PRIMARY'),
               seq_in_index
        from information_schema.statistics
        where table_schema = @schema and table_name = @table
        order by index_name, seq_in_index
        """;

    /// <summary>外键：key_column_usage 自带被引用位置，复合键按 ordinal_position 保序。</summary>
    public const string ForeignKeys = """
        select constraint_name,
               column_name,
               referenced_table_schema,
               referenced_table_name,
               referenced_column_name
        from information_schema.key_column_usage
        where table_schema = @schema
          and table_name = @table
          and referenced_table_name is not null
        order by constraint_name, ordinal_position
        """;

    /// <summary>视图定义：取 information_schema.views 的视图正文。</summary>
    public const string ViewDefinition = """
        select view_definition
        from information_schema.views
        where table_schema = @schema and table_name = @name
        """;

    /// <summary>例程定义：返回例程类型与 routine_definition 正文。</summary>
    public const string RoutineDefinition = """
        select routine_type, routine_definition
        from information_schema.routines
        where routine_schema = @schema and routine_name = @name
        """;

    /// <summary>触发器定义：返回触发时机、事件、对象表与动作语句。</summary>
    public const string TriggerDefinition = """
        select action_timing, event_manipulation, event_object_table, action_statement
        from information_schema.triggers
        where trigger_schema = @schema and trigger_name = @name
        """;

    /// <summary>行数估算只读统计，不扫表。</summary>
    public const string RowEstimate = """
        select table_rows
        from information_schema.tables
        where table_schema = @schema and table_name = @table
        """;

    /// <summary>基数取索引首列统计，作为去重估算；没有索引就没有。</summary>
    public const string ColumnCardinality = """
        select column_name, cardinality
        from information_schema.statistics
        where table_schema = @schema and table_name = @table
          and seq_in_index = 1
          and cardinality is not null
        """;

    /// <summary>表 DDL 优先用服务器原文；这里只拼标识符，值不进来。</summary>
    public static string ShowCreateTable(string schema, string table) =>
        "show create table " + QuoteIdentifier(schema) + "." + QuoteIdentifier(table);

    /// <summary>按 MySQL 反引号规则转义标识符，内部反引号翻倍。</summary>
    /// <param name="identifier">待转义的标识符。</param>
    /// <returns>可拼入 SQL 文本的反引号包裹标识符。</returns>
    public static string QuoteIdentifier(string identifier) =>
        "`" + identifier.Replace("`", "``", StringComparison.Ordinal) + "`";
}

/// <summary>
/// 结果集到元数据的映射。独立成静态方法，契约测试可以用 DataTable 直接喂行，
/// 不依赖真实服务器。
/// </summary>
public static class MySqlCatalogMap
{
    /// <summary>目录容器行 → 容器信息；MySQL 中 schema 名同时作为容器名。</summary>
    public static ContainerInfo Container(DbDataReader reader)
    {
        var name = reader.GetString(0);
        return new ContainerInfo(name, name);
    }

    /// <summary>对象目录行 → 元数据对象（模式、名、类型）。</summary>
    public static DbObject Object(DbDataReader reader) =>
        new(reader.GetString(0), reader.GetString(1), reader.GetString(2).ToLowerInvariant());

    /// <summary>列目录行 → 列元数据；生成列状态由 extra 原文解析。</summary>
    public static ColumnInfo Column(DbDataReader reader)
    {
        var (isGenerated, generatedKind) = MapGenerated(reader.IsDBNull(8) ? null : reader.GetString(8));
        return new ColumnInfo(
            reader.GetString(0),
            reader.GetString(1),
            AsBool(reader, 2),
            AsInt(reader, 3),
            AsBool(reader, 4),
            AsBool(reader, 5),
            reader.IsDBNull(6) ? null : reader.GetString(6),
            reader.IsDBNull(7) ? Convert.ToString(reader.GetValue(7), CultureInfo.InvariantCulture) : null,
            isGenerated,
            generatedKind);
    }

    /// <summary>
    /// <c>information_schema.columns.extra</c>：<c>VIRTUAL GENERATED</c> 为虚拟生成列，
    /// <c>STORED GENERATED</c> 为存储生成列；其余取值（auto_increment、on update 等）不是生成列。
    /// extra 为 DBNull 时回未知，不压成 false。
    /// </summary>
    /// <param name="extra">目录读取的 extra 原文；缺列为 null。</param>
    /// <returns>生成列状态与存储口径；无法判定时两者均为 null。</returns>
    internal static (bool? IsGenerated, GeneratedColumnKind? GeneratedKind) MapGenerated(string? extra)
    {
        if (extra is null)
        {
            return (null, null);
        }

        if (extra.Contains("STORED GENERATED", StringComparison.Ordinal))
        {
            return (true, GeneratedColumnKind.Stored);
        }

        return extra.Contains("VIRTUAL GENERATED", StringComparison.Ordinal)
            ? (true, GeneratedColumnKind.Virtual)
            : (false, null);
    }

    /// <summary>外键目录行 → 外键信息（本列、被引用模式 / 表 / 列）。</summary>
    public static ForeignKeyInfo ForeignKey(DbDataReader reader) => new(
        reader.GetString(0),
        reader.GetString(1),
        reader.GetString(2),
        reader.GetString(3),
        reader.GetString(4));

    /// <summary>索引行 → 按索引名聚合；列顺序沿用 seq_in_index 的读入顺序。</summary>
    public static IReadOnlyList<IndexInfo> Indexes(IReadOnlyList<(string Name, string Column, bool Unique, bool Primary)> rows) =>
        rows.GroupBy(static row => row.Name, StringComparer.Ordinal)
            .Select(group => new IndexInfo(
                group.Key,
                group.Select(static row => row.Column).ToArray(),
                group.First().Unique,
                group.First().Primary))
            .ToArray();

    /// <summary>MySQL 的布尔表达式回来是 0/1，不能直接 GetBoolean。</summary>
    internal static bool AsBool(DbDataReader reader, int ordinal) =>
        !reader.IsDBNull(ordinal) && AsLong(reader, ordinal) != 0;

    internal static int AsInt(DbDataReader reader, int ordinal) =>
        (int)AsLong(reader, ordinal);

    internal static long AsLong(DbDataReader reader, int ordinal)
    {
        var value = reader.GetValue(ordinal);
        return value switch
        {
            long l => l,
            int i => i,
            short s => s,
            byte b => b,
            decimal d => (long)d,
            double d when d >= long.MinValue && d <= long.MaxValue => (long)d,
            string s => long.Parse(s, CultureInfo.InvariantCulture),
            _ => Convert.ToInt64(value, CultureInfo.InvariantCulture),
        };
    }
}

internal sealed class MySqlSession : RelationalSession
{
    public MySqlSession(MySqlConnection connection, bool readOnly)
        : base(connection, MySqlProviderFactory.MySqlDescriptor, readOnly)
    {
    }

    protected override string PingSql => "select 1";

    protected override async Task<IReadOnlyList<ContainerInfo>> LoadContainersAsync(CancellationToken cancellationToken)
    {
        var result = new List<ContainerInfo>();
        await using var command = Connection.CreateCommand();
        command.CommandText = MySqlCatalogSql.Containers;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(MySqlCatalogMap.Container(reader));
        }

        return result;
    }

    protected override async Task<IReadOnlyList<DbObject>> LoadObjectsAsync(
        string container,
        CancellationToken cancellationToken)
    {
        var result = new List<DbObject>();
        await using var command = Connection.CreateCommand();
        command.CommandText = MySqlCatalogSql.Objects;
        AddParameter(command, "schema", container);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(MySqlCatalogMap.Object(reader));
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
        command.CommandText = MySqlCatalogSql.Columns;
        AddParameter(command, "schema", container);
        AddParameter(command, "table", objectName);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(MySqlCatalogMap.Column(reader));
        }

        return result;
    }

    protected override async Task<IReadOnlyList<IndexInfo>> LoadIndexesAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken)
    {
        var rows = new List<(string, string, bool, bool)>();
        await using var command = Connection.CreateCommand();
        command.CommandText = MySqlCatalogSql.Indexes;
        AddParameter(command, "schema", container);
        AddParameter(command, "table", objectName);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add((
                reader.GetString(0),
                reader.GetString(1),
                MySqlCatalogMap.AsBool(reader, 2),
                MySqlCatalogMap.AsBool(reader, 3)));
        }

        return MySqlCatalogMap.Indexes(rows);
    }

    protected override async Task<IReadOnlyList<ForeignKeyInfo>> LoadForeignKeysAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken)
    {
        var result = new List<ForeignKeyInfo>();
        await using var command = Connection.CreateCommand();
        command.CommandText = MySqlCatalogSql.ForeignKeys;
        AddParameter(command, "schema", container);
        AddParameter(command, "table", objectName);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(MySqlCatalogMap.ForeignKey(reader));
        }

        return result;
    }

    /// <summary>
    /// 定义：视图、例程、触发器在 information_schema 里只有正文，缺参数与选项，
    /// 所以如实标注“来自目录，非完整 DDL”；表直接 show create table 拿原文。
    /// </summary>
    protected override async Task<string?> LoadDefinitionAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken)
    {
        await using (var command = Connection.CreateCommand())
        {
            command.CommandText = MySqlCatalogSql.ViewDefinition;
            AddParameter(command, "schema", container);
            AddParameter(command, "name", objectName);
            if (await command.ExecuteScalarAsync(cancellationToken) is string view && view.Length > 0)
            {
                return "create or replace view " + MySqlCatalogSql.QuoteIdentifier(container) + "."
                       + MySqlCatalogSql.QuoteIdentifier(objectName) + " as\n" + view.Trim();
            }
        }

        await using (var command = Connection.CreateCommand())
        {
            command.CommandText = MySqlCatalogSql.RoutineDefinition;
            AddParameter(command, "schema", container);
            AddParameter(command, "name", objectName);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                var kind = reader.GetString(0).ToLowerInvariant();
                var body = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                return "-- 例程体来自 information_schema.routines，不含参数列表与特性\ncreate "
                       + kind + " " + MySqlCatalogSql.QuoteIdentifier(container) + "."
                       + MySqlCatalogSql.QuoteIdentifier(objectName) + "()\n" + body.Trim();
            }
        }

        await using (var command = Connection.CreateCommand())
        {
            command.CommandText = MySqlCatalogSql.TriggerDefinition;
            AddParameter(command, "schema", container);
            AddParameter(command, "name", objectName);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                return "create trigger " + MySqlCatalogSql.QuoteIdentifier(objectName) + "\n  "
                       + reader.GetString(0) + " " + reader.GetString(1) + " on "
                       + MySqlCatalogSql.QuoteIdentifier(container) + "."
                       + MySqlCatalogSql.QuoteIdentifier(reader.GetString(2)) + "\n  for each row\n"
                       + (reader.IsDBNull(3) ? string.Empty : reader.GetString(3).Trim());
            }
        }

        try
        {
            await using var command = Connection.CreateCommand();
            command.CommandText = MySqlCatalogSql.ShowCreateTable(container, objectName);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken) && reader.FieldCount >= 2 && !reader.IsDBNull(1))
            {
                return reader.GetString(1);
            }
        }
        catch (MySqlException ex) when (ex.Number is 1146)
        {
            // 1146 表示对象不是表：例程与触发器由上方分支覆盖，这里落到列元数据生成的摘要。
        }

        var columns = await LoadColumnsAsync(container, objectName, cancellationToken);
        if (columns.Count == 0)
        {
            return null;
        }

        var lines = columns.Select(static column =>
        {
            var line = "  " + MySqlCatalogSql.QuoteIdentifier(column.Name) + " " + column.TypeName;
            line += column.Nullable ? " null" : " not null";
            if (column.IsIdentity)
            {
                line += " auto_increment";
            }

            return line;
        }).ToList();
        var keys = columns.Where(static column => column.IsPrimaryKey)
            .Select(static column => MySqlCatalogSql.QuoteIdentifier(column.Name))
            .ToArray();
        if (keys.Length > 0)
        {
            lines.Add("  primary key (" + string.Join(", ", keys) + ")");
        }

        return "-- 由列元数据生成，非服务器原始 DDL\ncreate table "
               + MySqlCatalogSql.QuoteIdentifier(container) + "."
               + MySqlCatalogSql.QuoteIdentifier(objectName) + " (\n"
               + string.Join(",\n", lines) + "\n);";
    }

    /// <summary>
    /// 采样：行数来自 information_schema.tables 的估算，去重估算来自索引基数，
    /// 不额外扫表；因此不给空值比例与高频值，界面照实标注。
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

        double? rows = null;
        await using (var command = Connection.CreateCommand())
        {
            command.CommandText = MySqlCatalogSql.RowEstimate;
            AddParameter(command, "schema", container);
            AddParameter(command, "table", objectName);
            if (await command.ExecuteScalarAsync(cancellationToken) is { } value && value is not DBNull)
            {
                rows = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            }
        }

        var cardinality = new Dictionary<string, double?>(StringComparer.Ordinal);
        await using (var command = Connection.CreateCommand())
        {
            command.CommandText = MySqlCatalogSql.ColumnCardinality;
            AddParameter(command, "schema", container);
            AddParameter(command, "table", objectName);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                cardinality[reader.GetString(0)] = reader.IsDBNull(1)
                    ? null
                    : Convert.ToDouble(reader.GetValue(1), CultureInfo.InvariantCulture);
            }
        }

        var samples = columns
            .Select(column => new ColumnSample(
                column.Name,
                column.TypeName,
                null,
                cardinality.TryGetValue(column.Name, out var distinct) ? distinct : null,
                null,
                null,
                Array.Empty<string>()))
            .ToArray();

        return new TableSample(container, objectName, rows, DateTimeOffset.Now, cardinality.Count > 0, samples);
    }

    protected override ProviderException Translate(DbException exception) =>
        exception is MySqlException { InnerException: IOException or TimeoutException or SocketException }
            ? new ProviderException(ProviderErrorKind.Unreachable, "连接已断开，检查网络或服务器是否仍在运行", exception)
            : exception is MySqlException mysql
                ? MapError(mysql)
                : new ProviderException(ProviderErrorKind.Unknown, exception.Message, exception);

    internal static ProviderException MapError(MySqlException exception) =>
        exception.Number switch
        {
            1045 => new ProviderException(ProviderErrorKind.Authentication, exception.Message, exception),
            1044 or 1142 or 1143 => new ProviderException(ProviderErrorKind.Permission, exception.Message, exception),
            // 1042 无法连接到主机，归网络不可达；1049 未知库归对象不存在类。
            1042 => new ProviderException(ProviderErrorKind.Unreachable, exception.Message, exception),
            1049 => new ProviderException(ProviderErrorKind.Syntax, exception.Message, exception),
            1064 or 1146 or 1054 => new ProviderException(ProviderErrorKind.Syntax, exception.Message, exception),
            1062 or 1451 or 1452 => new ProviderException(ProviderErrorKind.Constraint, exception.Message, exception),
            1317 => new ProviderException(ProviderErrorKind.Cancelled, exception.Message, exception),
            // -1 = CommandTimeoutExpired，3024 = QueryTimeout，归超时；与 SQL Server -2 的口径对齐。
            -1 or 3024 => new ProviderException(ProviderErrorKind.Timeout, exception.Message, exception),
            1792 => new ProviderException(ProviderErrorKind.ReadOnlyViolation, exception.Message, exception),
            _ => new ProviderException(ProviderErrorKind.Unknown, exception.Message, exception),
        };

    private static void AddParameter(DbCommand command, string name, string value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
