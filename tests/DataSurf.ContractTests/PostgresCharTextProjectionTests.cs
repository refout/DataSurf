using System.Data;
using DataSurf.Abstractions;
using DataSurf.Providers.Postgres;

namespace DataSurf.ContractTests;

/// <summary>
/// PostgreSQL 目录里的 <c>"char"</c> 类型列（<c>pg_attribute.attgenerated</c>、<c>pg_type.typtype</c>，
/// OID 18）必须在 SQL 侧强转为 <c>text</c> 再交回 Npgsql：Npgsql 无法把内部 <c>"char"</c> 当字符串读，
/// 直接 <c>GetString</c> 会在目录读取路径上崩溃。本类锁定九列读取顺序，并在真实库上分别兜住这两条路径。
/// </summary>
public sealed class PostgresCharTextProjectionTests
{
    private const string ConnectionString =
        "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe";

    /// <summary>
    /// 按目录查询的九列顺序喂一行内存数据，核对映射口径；不连库，用来守住字段顺序不被下游改动打乱。
    /// </summary>
    [Fact]
    public void ColumnMap_ReadsNineColumns_InCatalogOrder()
    {
        using var reader = Table(
            ("name", typeof(string), "id"),
            ("type", typeof(string), "integer"),
            ("nullable", typeof(bool), false),
            ("ordinal", typeof(int), 1),
            ("primaryKey", typeof(bool), true),
            ("identity", typeof(bool), false),
            ("comment", typeof(string), DBNull.Value),
            ("default", typeof(string), DBNull.Value),
            ("attgenerated", typeof(string), string.Empty)).CreateDataReader();

        Assert.True(reader.Read());
        var column = PostgresCatalogMap.Column(reader, includeGenerated: true);

        Assert.Equal("id", column.Name);
        Assert.Equal("integer", column.TypeName);
        Assert.False(column.Nullable);
        Assert.Equal(1, column.Ordinal);
        Assert.True(column.IsPrimaryKey);
        Assert.False(column.IsIdentity);
        Assert.Null(column.Comment);
        Assert.Null(column.DefaultValue);
        Assert.False(column.IsGenerated);
        Assert.Null(column.GeneratedKind);
    }

    /// <summary>
    /// 门控集成：在真实库建普通表，走列目录查询读取 <c>attgenerated</c>（<c>"char"</c>）路径。
    /// 仅当环境变量 <c>DS_PG_PROBE=1</c> 时连接 10.0.0.10:54321/datasurf_probe；未设置时直接跳过，CI 不依赖网络。
    /// </summary>
    [Fact]
    public async Task CatalogColumns_ReadAttgenerated_AsText()
    {
        if (!ProbeEnabled)
        {
            return;
        }

        await using var session = await OpenProbeSessionAsync();
        await session.PingAsync(CancellationToken.None);

        const string table = "ds_it_char_att_probe";
        var schema = await CurrentSchemaAsync(session);

        try
        {
            await session.ExecuteAsync($"drop table if exists {table}", CancellationToken.None);
            await session.ExecuteAsync(
                $"create table {table}(id int primary key, label text not null, score int)",
                CancellationToken.None);

            var columns = await session.GetColumnsAsync(schema, table, CancellationToken.None);

            Assert.Equal(3, columns.Count);
            Assert.True(columns.Single(static column => column.Name == "id").IsPrimaryKey);
            Assert.False(columns.Single(static column => column.Name == "label").Nullable);
        }
        finally
        {
            await session.ExecuteAsync($"drop table if exists {table}", CancellationToken.None);
        }
    }

    /// <summary>
    /// 门控集成：在真实库建枚举类型，走类型定义查询读取 <c>typtype</c>（<c>"char"</c>）路径。
    /// 仅当环境变量 <c>DS_PG_PROBE=1</c> 时连接；未设置时直接跳过。
    /// </summary>
    [Fact]
    public async Task TypeDefinition_ReadTyptype_AsText()
    {
        if (!ProbeEnabled)
        {
            return;
        }

        await using var session = await OpenProbeSessionAsync();
        await session.PingAsync(CancellationToken.None);

        const string colorType = "ds_it_char_typtype_probe";
        var schema = await CurrentSchemaAsync(session);

        try
        {
            await session.ExecuteAsync($"drop type if exists {colorType}", CancellationToken.None);
            await session.ExecuteAsync(
                $"create type {colorType} as enum ('red', 'green', 'blue')",
                CancellationToken.None);

            var definition = await session.GetObjectDefinitionAsync(schema, colorType, CancellationToken.None);

            Assert.NotNull(definition);
            Assert.Contains("create type", definition, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("red", definition, StringComparison.Ordinal);
        }
        finally
        {
            await session.ExecuteAsync($"drop type if exists {colorType}", CancellationToken.None);
        }
    }

    private static bool ProbeEnabled =>
        Environment.GetEnvironmentVariable("DS_PG_PROBE") == "1";

    private static async Task<IDbSession> OpenProbeSessionAsync()
    {
        var factory = new PostgresProviderFactory();
        return await factory.OpenAsync(
            new ConnectionProfile("postgres", "char-text-probe", ConnectionString),
            CancellationToken.None);
    }

    private static async Task<string> CurrentSchemaAsync(IDbSession session)
    {
        var result = await session.ExecuteAsync("select current_schema", CancellationToken.None);
        return Convert.ToString(result.Rows[0][0])!;
    }

    private static DataTable Table(params (string Name, Type Type, object Value)[] columns)
    {
        var table = new DataTable();
        foreach (var (name, type, _) in columns)
        {
            table.Columns.Add(name, type);
        }

        var row = table.NewRow();
        foreach (var (name, _, value) in columns)
        {
            row[name] = value;
        }

        table.Rows.Add(row);
        return table;
    }
}
