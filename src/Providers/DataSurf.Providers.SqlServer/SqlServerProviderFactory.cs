using System.Data.Common;
using System.Globalization;
using DataSurf.Abstractions;
using DataSurf.Providers.Sql.Common;
using Microsoft.Data.SqlClient;

namespace DataSurf.Providers.SqlServer;

/// <summary>
/// SQL Server 的 provider 入口。目录查询走 sys.*，对象定义走 OBJECT_DEFINITION，
/// 表 DDL 由目录拼装并标注为生成；Desktop 层不出现任何 T-SQL。
/// </summary>
public sealed class SqlServerProviderFactory : RelationalProviderFactory
{
    /// <summary>SQL Server provider 的静态描述：标识、显示名与已声明的能力位。</summary>
    public static readonly ProviderDescriptor SqlServerDescriptor = new(
        "sqlserver",
        "SQL Server",
        Capabilities.Query | Capabilities.Metadata | Capabilities.SchemaBrowse |
        Capabilities.Transactions | Capabilities.Metrics | Capabilities.SqlFacts |
        Capabilities.SchemaEdit | Capabilities.BulkWrite | Capabilities.SampleValues);

    /// <inheritdoc />
    public override ProviderDescriptor Descriptor => SqlServerDescriptor;

    /// <inheritdoc />
    protected override DbConnection CreateConnection(string connectionString) =>
        new SqlConnection(connectionString);

    /// <summary>
    /// TLS 并进连接串。SqlClient 只认 Encrypt/TrustServerCertificate，不能指定根证书与
    /// 客户端证书，这两种配置直接拒绝，不给“看起来生效”的假象。
    /// </summary>
    internal static string BuildConnectionString(ConnectionProfile profile)
    {
        if (profile.Tls is { } tls)
        {
            if (tls.RootCertificate is { Length: > 0 } || tls.ClientCertificate is { Length: > 0 } || tls.ClientKey is { Length: > 0 })
            {
                throw new ProviderException(
                    ProviderErrorKind.Authentication,
                    "SQL Server 驱动不支持按文件指定根证书或客户端证书，只能在系统证书库里部署；已拒绝连接以避免降级为不校验证书");
            }
        }

        var builder = new SqlConnectionStringBuilder(profile.ConnectionString);
        switch (profile.Tls?.Mode ?? TlsMode.Prefer)
        {
            case TlsMode.Disable:
                builder.Encrypt = SqlConnectionEncryptOption.Optional;
                builder.TrustServerCertificate = true;
                break;
            case TlsMode.Require:
                builder.Encrypt = SqlConnectionEncryptOption.Mandatory;
                builder.TrustServerCertificate = false;
                break;
            case TlsMode.VerifyCA:
                // Mandatory 校验证书链但不校验主机名，对应 PostgreSQL verify-ca 口径；不开启信任服务器证书。
                builder.Encrypt = SqlConnectionEncryptOption.Mandatory;
                builder.TrustServerCertificate = false;
                break;
            case TlsMode.VerifyFull:
                builder.Encrypt = SqlConnectionEncryptOption.Strict;
                builder.TrustServerCertificate = false;
                break;
            default:
                builder.Encrypt = SqlConnectionEncryptOption.Optional;
                builder.TrustServerCertificate = true;
                break;
        }

        if (profile.ConnectTimeoutSeconds is { } connectTimeout and > 0)
        {
            builder.ConnectTimeout = connectTimeout;
        }

        return builder.ConnectionString;
    }

    /// <inheritdoc />
    protected override DbConnection CreateConnection(ConnectionProfile profile) =>
        new SqlConnection(BuildConnectionString(profile));

    /// <inheritdoc />
    protected override IDbSession CreateSession(DbConnection connection, bool readOnly) =>
        new SqlServerSession((SqlConnection)connection, readOnly);

    /// <summary>
    /// SQL Server 没有等价于 PostgreSQL 的会话级只读开关，这里不假装开启：
    /// 只读完全由会话层的写语句拦截保证，能力位也因此不声明 ServerEnforcedReadOnly。
    /// </summary>
    protected override Task EnforceReadOnlyAsync(DbConnection connection, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    /// <inheritdoc />
    protected override ProviderException TranslateOpen(DbException exception) =>
        exception is SqlException sql
            ? SqlServerSession.MapError(sql)
            : new ProviderException(ProviderErrorKind.Unreachable, exception.Message, exception);
}

/// <summary>目录查询语句集中在这里，契约测试直接断言文本。</summary>
public static class SqlServerCatalogSql
{
    /// <summary>容器目录：排除系统与内置库后的 schema 名清单。</summary>
    public const string Containers = """
        select s.name
        from sys.schemas s
        where s.name not in ('sys', 'INFORMATION_SCHEMA', 'guest')
          and s.name not like 'db[_]%'
        order by s.name
        """;

    /// <summary>对象目录：表、视图、过程、函数、触发器、同义词，按类型与名排序。</summary>
    public const string Objects = """
        select s.name as schema_name,
               o.name as object_name,
               case o.type
                   when 'U' then 'table'
                   when 'V' then 'view'
                   when 'P' then 'procedure'
                   when 'FN' then 'function'
                   when 'IF' then 'function'
                   when 'TF' then 'function'
                   when 'TR' then 'trigger'
                   when 'SN' then 'synonym'
                   else lower(o.type)
               end as kind
        from sys.objects o
        join sys.schemas s on s.schema_id = o.schema_id
        where s.name = @schema
          and o.type in ('U', 'V', 'P', 'FN', 'IF', 'TF', 'TR', 'SN')
          and o.is_ms_shipped = 0
        order by kind, o.name
        """;

    /// <summary>列：长度/精度按类型拼回可读类型名，注释取 MS_Description 扩展属性。</summary>
    public const string Columns = """
        select c.name,
               t.name +
               case
                   when t.name in ('varchar', 'char', 'varbinary', 'binary')
                       then '(' + case when c.max_length = -1 then 'max'
                                       else cast(c.max_length as varchar(10)) end + ')'
                   when t.name in ('nvarchar', 'nchar')
                       then '(' + case when c.max_length = -1 then 'max'
                                       else cast(c.max_length / 2 as varchar(10)) end + ')'
                   when t.name in ('decimal', 'numeric')
                       then '(' + cast(c.precision as varchar(10)) + ',' + cast(c.scale as varchar(10)) + ')'
                   when t.name in ('datetime2', 'time', 'datetimeoffset')
                       then '(' + cast(c.scale as varchar(10)) + ')'
                   else ''
               end as type_name,
               c.is_nullable,
               c.column_id,
               cast(case when exists (
                   select 1
                   from sys.indexes i
                   join sys.index_columns ic
                     on ic.object_id = i.object_id and ic.index_id = i.index_id
                   where i.object_id = c.object_id
                     and i.is_primary_key = 1
                     and ic.column_id = c.column_id
               ) then 1 else 0 end as bit) as is_primary_key,
               c.is_identity,
               c.is_computed,
               (
                   select cast(ep.value as nvarchar(4000))
                   from sys.extended_properties ep
                   where ep.class = 1
                     and ep.major_id = c.object_id
                     and ep.minor_id = c.column_id
                     and ep.name = 'MS_Description'
               ) as comment,
               (
                   select dc.definition
                   from sys.default_constraints dc
                   where dc.parent_object_id = c.object_id
                     and dc.parent_column_id = c.column_id
               ) as default_value
        from sys.columns c
        join sys.types t on t.user_type_id = c.user_type_id
        join sys.objects o on o.object_id = c.object_id
        join sys.schemas s on s.schema_id = o.schema_id
        where s.name = @schema and o.name = @table
        order by c.column_id
        """;

    /// <summary>索引目录：按索引名列回索引名、列、唯一性与主键标记。</summary>
    public const string Indexes = """
        select i.name,
               c.name as column_name,
               i.is_unique,
               i.is_primary_key
        from sys.indexes i
        join sys.index_columns ic
          on ic.object_id = i.object_id and ic.index_id = i.index_id
        join sys.columns c
          on c.object_id = ic.object_id and c.column_id = ic.column_id
        join sys.objects o on o.object_id = i.object_id
        join sys.schemas s on s.schema_id = o.schema_id
        where s.name = @schema
          and o.name = @table
          and i.is_hypothetical = 0
          and ic.is_included_column = 0
        order by i.name, ic.key_ordinal
        """;

    /// <summary>外键目录：返回约束名、本列、被引用模式 / 表 / 列。</summary>
    public const string ForeignKeys = """
        select fk.name,
               pc.name as column_name,
               rs.name as ref_schema,
               rt.name as ref_table,
               rc.name as ref_column
        from sys.foreign_keys fk
        join sys.foreign_key_columns fkc on fkc.constraint_object_id = fk.object_id
        join sys.objects o on o.object_id = fk.parent_object_id
        join sys.schemas s on s.schema_id = o.schema_id
        join sys.columns pc on pc.object_id = fkc.parent_object_id and pc.column_id = fkc.parent_column_id
        join sys.objects rt on rt.object_id = fkc.referenced_object_id
        join sys.schemas rs on rs.schema_id = rt.schema_id
        join sys.columns rc on rc.object_id = fkc.referenced_object_id and rc.column_id = fkc.referenced_column_id
        where s.name = @schema
          and o.name = @table
        order by fk.name, fkc.constraint_column_id
        """;

    /// <summary>视图、过程、函数、触发器的服务器原文；表没有等价函数。</summary>
    public const string Definition = """
        select o.type, object_definition(o.object_id)
        from sys.objects o
        join sys.schemas s on s.schema_id = o.schema_id
        where s.name = @schema
          and o.name = @name
          and o.type in ('V', 'P', 'FN', 'IF', 'TF', 'TR')
        """;

    /// <summary>行数只读分区统计，需要 VIEW DATABASE STATE；权限不足时降级为无估算。</summary>
    public const string RowEstimate = """
        select sum(ps.row_count)
        from sys.dm_db_partition_stats ps
        join sys.objects o on o.object_id = ps.object_id
        join sys.schemas s on s.schema_id = o.schema_id
        where s.name = @schema
          and o.name = @table
          and ps.index_id in (0, 1)
        """;

    /// <summary>按 T-SQL 方括号规则转义标识符，内部方括号翻倍。</summary>
    /// <param name="identifier">待转义的标识符。</param>
    /// <returns>可拼入 SQL 文本的方括号包裹标识符。</returns>
    public static string QuoteIdentifier(string identifier) =>
        "[" + identifier.Replace("]", "]]", StringComparison.Ordinal) + "]";
}

/// <summary>结果集到元数据的映射；测试用 DataTable 喂行，不依赖服务器。</summary>
public static class SqlServerCatalogMap
{
    /// <summary>目录容器行 → 容器信息；SQL Server 中 schema 名同时作为容器名。</summary>
    public static ContainerInfo Container(DbDataReader reader)
    {
        var name = reader.GetString(0);
        return new ContainerInfo(name, name);
    }

    /// <summary>对象目录行 → 元数据对象（模式、名、类型）。</summary>
    public static DbObject Object(DbDataReader reader) =>
        new(reader.GetString(0), reader.GetString(1), reader.GetString(2).ToLowerInvariant());

    /// <summary>列目录行 → 列元数据；计算列与行版本类型在此归类。</summary>
    public static ColumnInfo Column(DbDataReader reader)
    {
        var typeName = reader.GetString(1);
        var (isGenerated, generatedKind) = MapComputed(reader.GetBoolean(6));
        return new ColumnInfo(
            reader.GetString(0),
            typeName,
            reader.GetBoolean(2),
            reader.GetInt32(3),
            reader.GetBoolean(4),
            reader.GetBoolean(5) || IsRowVersionType(typeName),
            reader.IsDBNull(7) ? null : reader.GetString(7),
            reader.IsDBNull(8) ? null : reader.GetString(8),
            isGenerated,
            generatedKind);
    }

    /// <summary>
    /// <c>sys.columns.is_computed</c> 为 1 即计算列。该目录位不区分 PERSISTED 与非持久化，
    /// 因此存储口径留空，不在此伪造 stored/virtual。
    /// </summary>
    /// <param name="isComputed">目录读取的 <c>is_computed</c> 位。</param>
    /// <returns>生成列状态与存储口径；口径未知时为 null。</returns>
    internal static (bool? IsGenerated, GeneratedColumnKind? GeneratedKind) MapComputed(bool isComputed) =>
        (isComputed, null);

    /// <summary>
    /// <c>rowversion</c> 与 <c>timestamp</c> 是同义的行版本类型，由服务器维护、不能显式写入。
    /// 二者与 identity 同属服务器生成列，复用既有 <see cref="ColumnInfo.IsIdentity"/>
    /// 标记识别为不可编辑，不另设一套标记；类型名比较大小写不敏感。
    /// </summary>
    internal static bool IsRowVersionType(string typeName) =>
        typeName.Equals("rowversion", StringComparison.OrdinalIgnoreCase)
        || typeName.Equals("timestamp", StringComparison.OrdinalIgnoreCase);

    /// <summary>外键目录行 → 外键信息（本列、被引用模式 / 表 / 列）。</summary>
    public static ForeignKeyInfo ForeignKey(DbDataReader reader) => new(
        reader.GetString(0),
        reader.GetString(1),
        reader.GetString(2),
        reader.GetString(3),
        reader.GetString(4));

    /// <summary>索引行 → 按索引名聚合，列顺序沿用 key_ordinal 的读入顺序。</summary>
    public static IReadOnlyList<IndexInfo> Indexes(IReadOnlyList<(string Name, string Column, bool Unique, bool Primary)> rows) =>
        rows.GroupBy(static row => row.Name, StringComparer.Ordinal)
            .Select(group => new IndexInfo(
                group.Key,
                group.Select(static row => row.Column).ToArray(),
                group.First().Unique,
                group.First().Primary))
            .ToArray();
}

internal sealed class SqlServerSession : RelationalSession
{
    public SqlServerSession(SqlConnection connection, bool readOnly)
        : base(connection, SqlServerProviderFactory.SqlServerDescriptor, readOnly)
    {
    }

    protected override string PingSql => "select 1";

    /// <summary>
    /// SQL Server 没有 explain 语句，估算计划靠 SHOWPLAN_ALL 开关：打开后发同一条 SQL，
    /// 服务器只返回计划行不执行。开关必须成对，异常时也要关掉，否则后续查询只看计划不跑。
    /// </summary>
    public override async Task<QueryResult> ExplainAsync(string text, CancellationToken cancellationToken)
    {
        await ExecuteAsync("set showplan_all on", cancellationToken);
        try
        {
            return await ExecuteAsync(text, cancellationToken);
        }
        finally
        {
            try
            {
                await ExecuteAsync("set showplan_all off", cancellationToken);
            }
            catch (SqlException)
            {
                // 连接已断时关不掉开关；原始异常更有价值，不在这里覆盖它
            }
        }
    }

    /// <summary>估算计划原文：SHOWPLAN_ALL 开关包住目标语句，服务器只回计划行不执行。</summary>
    public override Task<QueryResult> ExplainPlanRawAsync(string text, CancellationToken cancellationToken) =>
        ExplainAsync(text, cancellationToken);

    /// <summary>
    /// Analyze 计划：STATISTICS PROFILE 开关包住目标语句并真执行；profile 结果集带
    /// 实际 Rows / Executes。开关成对出现，异常路径也要关掉，否则后续查询只回计划。
    /// </summary>
    public override async Task<QueryResult> ExplainAnalyzeAsync(string text, CancellationToken cancellationToken)
    {
        await ExecuteAsync("set statistics profile on", cancellationToken);
        try
        {
            return await ReadProfileAsync(text, cancellationToken);
        }
        finally
        {
            try
            {
                await ExecuteAsync("set statistics profile off", cancellationToken);
            }
            catch (SqlException)
            {
                // 连接已断时关不掉开关；原始异常更有价值，不在这里覆盖它
            }
        }
    }

    private async Task<QueryResult> ReadProfileAsync(string text, CancellationToken cancellationToken)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        await using var command = Connection.CreateCommand();
        command.CommandText = text;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        stopwatch.Stop();

        QueryResult? fallback = null;
        do
        {
            var columns = new ColumnInfo[reader.FieldCount];
            for (var i = 0; i < reader.FieldCount; i++)
            {
                columns[i] = new ColumnInfo(reader.GetName(i), reader.GetDataTypeName(i), true, i);
            }

            var rows = new List<object?[]>();
            while (await reader.ReadAsync(cancellationToken))
            {
                var values = new object?[reader.FieldCount];
                for (var i = 0; i < reader.FieldCount; i++)
                {
                    values[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                }

                rows.Add(values);
            }

            var result = new QueryResult(columns, rows, rows.Count, stopwatch.Elapsed, null);
            if (IsProfileResult(columns))
            {
                return result;
            }

            fallback ??= result;
        }
        while (await reader.NextResultAsync(cancellationToken));

        // 目标实例经连接通道未回传实际计划结果集（实测 SQL Server 2022 on Linux 探针实例如此）。
        // 不能把普通数据结果集当成计划展示；结果集缺失时返回明确说明，由界面层如实呈现。
        return QueryResult.Empty(stopwatch.Elapsed, "当前 SQL Server 连接未返回实际执行计划（STATISTICS PROFILE 结果集缺失）");
    }

    private static bool IsProfileResult(ColumnInfo[] columns)
    {
        var names = columns.Select(static column => column.Name).ToArray();
        return names.Any(static name => name.Equals("Rows", StringComparison.OrdinalIgnoreCase))
            && names.Any(static name => name.Equals("Executes", StringComparison.OrdinalIgnoreCase));
    }

    protected override async Task<IReadOnlyList<ContainerInfo>> LoadContainersAsync(CancellationToken cancellationToken)
    {
        var result = new List<ContainerInfo>();
        await using var command = Connection.CreateCommand();
        command.CommandText = SqlServerCatalogSql.Containers;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(SqlServerCatalogMap.Container(reader));
        }

        return result;
    }

    protected override async Task<IReadOnlyList<DbObject>> LoadObjectsAsync(
        string container,
        CancellationToken cancellationToken)
    {
        var result = new List<DbObject>();
        await using var command = Connection.CreateCommand();
        command.CommandText = SqlServerCatalogSql.Objects;
        AddParameter(command, "schema", container);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(SqlServerCatalogMap.Object(reader));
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
        command.CommandText = SqlServerCatalogSql.Columns;
        AddParameter(command, "schema", container);
        AddParameter(command, "table", objectName);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(SqlServerCatalogMap.Column(reader));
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
        command.CommandText = SqlServerCatalogSql.Indexes;
        AddParameter(command, "schema", container);
        AddParameter(command, "table", objectName);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (reader.IsDBNull(0))
            {
                // 堆表没有索引名。
                continue;
            }

            rows.Add((reader.GetString(0), reader.GetString(1), reader.GetBoolean(2), reader.GetBoolean(3)));
        }

        return SqlServerCatalogMap.Indexes(rows);
    }

    protected override async Task<IReadOnlyList<ForeignKeyInfo>> LoadForeignKeysAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken)
    {
        var result = new List<ForeignKeyInfo>();
        await using var command = Connection.CreateCommand();
        command.CommandText = SqlServerCatalogSql.ForeignKeys;
        AddParameter(command, "schema", container);
        AddParameter(command, "table", objectName);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(SqlServerCatalogMap.ForeignKey(reader));
        }

        return result;
    }

    /// <summary>
    /// 视图、过程、函数、触发器取 OBJECT_DEFINITION 原文；表没有等价函数，
    /// 由 sys 目录生成并标注“生成，非原文”。
    /// </summary>
    protected override async Task<string?> LoadDefinitionAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken)
    {
        await using (var command = Connection.CreateCommand())
        {
            command.CommandText = SqlServerCatalogSql.Definition;
            AddParameter(command, "schema", container);
            AddParameter(command, "name", objectName);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken) && !reader.IsDBNull(1))
            {
                return reader.GetString(1).Trim();
            }
        }

        var columns = await LoadColumnsAsync(container, objectName, cancellationToken);
        if (columns.Count == 0)
        {
            return null;
        }

        var lines = columns.Select(static column =>
        {
            var line = "    " + SqlServerCatalogSql.QuoteIdentifier(column.Name) + " " + column.TypeName;
            if (column.IsIdentity && !SqlServerCatalogMap.IsRowVersionType(column.TypeName))
            {
                line += " identity(1,1)";
            }

            line += column.Nullable ? " null" : " not null";
            return line;
        }).ToList();
        var keys = columns.Where(static column => column.IsPrimaryKey)
            .Select(static column => SqlServerCatalogSql.QuoteIdentifier(column.Name))
            .ToArray();
        if (keys.Length > 0)
        {
            lines.Add("    constraint " + SqlServerCatalogSql.QuoteIdentifier("PK_" + objectName)
                      + " primary key (" + string.Join(", ", keys) + ")");
        }

        return "-- 由 sys 目录生成，非服务器原始 DDL\ncreate table "
               + SqlServerCatalogSql.QuoteIdentifier(container) + "."
               + SqlServerCatalogSql.QuoteIdentifier(objectName) + " (\n"
               + string.Join(",\n", lines) + "\n);";
    }

    /// <summary>
    /// 采样：行数取分区统计（可能因权限失败，失败就只给结构），列级去重没有
    /// 等价目录，如实留空，不猜。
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
        var fromStatistics = false;
        try
        {
            await using var command = Connection.CreateCommand();
            command.CommandText = SqlServerCatalogSql.RowEstimate;
            AddParameter(command, "schema", container);
            AddParameter(command, "table", objectName);
            if (await command.ExecuteScalarAsync(cancellationToken) is { } value && value is not DBNull)
            {
                rows = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                fromStatistics = true;
            }
        }
        catch (SqlException ex) when (ex.Number is 229 or 300)
        {
            // 没有 VIEW DATABASE STATE：不给行数估算，也不假装是 0
        }

        var samples = columns
            .Select(column => new ColumnSample(
                column.Name,
                column.TypeName,
                null,
                null,
                null,
                null,
                Array.Empty<string>()))
            .ToArray();

        return new TableSample(container, objectName, rows, DateTimeOffset.Now, fromStatistics, samples);
    }

    protected override ProviderException Translate(DbException exception) =>
        exception is SqlException sql
            ? MapError(sql)
            : new ProviderException(ProviderErrorKind.Unknown, exception.Message, exception);

    internal static ProviderException MapError(SqlException exception) =>
        exception.Number switch
        {
            18456 or 18452 => new ProviderException(ProviderErrorKind.Authentication, exception.Message, exception),
            229 or 230 => new ProviderException(ProviderErrorKind.Permission, exception.Message, exception),
            // 102 通用语法错、156 关键字附近语法错、207 列名无效、208 对象名无效都归语法/结构类。
            102 or 156 or 207 or 208 => new ProviderException(ProviderErrorKind.Syntax, exception.Message, exception),
            // 4060 无法打开指定库，归对象不存在类；258 连接等待响应超时，归网络不可达。
            4060 => new ProviderException(ProviderErrorKind.Syntax, exception.Message, exception),
            258 => new ProviderException(ProviderErrorKind.Unreachable, exception.Message, exception),
            2601 or 2627 or 547 => new ProviderException(ProviderErrorKind.Constraint, exception.Message, exception),
            1222 => new ProviderException(ProviderErrorKind.Cancelled, exception.Message, exception),
            3906 => new ProviderException(ProviderErrorKind.ReadOnlyViolation, exception.Message, exception),
            -2 => new ProviderException(ProviderErrorKind.Timeout, exception.Message, exception),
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
