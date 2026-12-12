using DataSurf.Abstractions;
using DataSurf.Providers.Sql.Common;
using Npgsql;

namespace DataSurf.Providers.Postgres;

/// <summary>
/// PG 会话按容器批量取列 / 索引 / 外键的实现，从主工厂文件拆出以控制单文件行数。
/// 批量失败（老版本缺列报 42703）由调用方按既有降级路径回退。
/// </summary>
internal sealed partial class PostgresSession : RelationalSession, IDbSession
{
    private const string ColumnsBatchSql = """
        select a.attname,
               format_type(a.atttypid, a.atttypmod) as data_type,
               (not a.attnotnull) as is_nullable,
               a.attnum,
               coalesce(pk.is_pk, false) as is_primary_key,
               coalesce((a.attidentity <> '' or pg_get_expr(ad.adbin, a.attrelid) like 'nextval%'), false) as is_identity,
               col_description(a.attrelid, a.attnum) as comment,
               pg_get_expr(ad.adbin, a.attrelid) as default_value,
               a.attgenerated::text,
               cl.relname as table_name
        from pg_class cl
        join pg_namespace n on n.oid = cl.relnamespace
        join pg_attribute a on a.attrelid = cl.oid and a.attnum > 0 and not a.attisdropped
        left join pg_attrdef ad on ad.adrelid = cl.oid and ad.adnum = a.attnum
        left join (
            select ix.indrelid, k.attnum, true as is_pk
            from pg_index ix
            join lateral unnest(ix.indkey) with ordinality as k(attnum, ord) on true
            where ix.indisprimary
        ) pk on pk.indrelid = cl.oid and pk.attnum = a.attnum
        where n.nspname = @schema
          and cl.relkind in ('r', 'p', 'v', 'm')
        order by cl.relname, a.attnum
        """;

    /// <summary>批量列查询的老版本降级：不读 attgenerated，生成状态回未知。</summary>
    private const string ColumnsBatchSqlLegacy = """
        select a.attname,
               format_type(a.atttypid, a.atttypmod) as data_type,
               (not a.attnotnull) as is_nullable,
               a.attnum,
               coalesce(pk.is_pk, false) as is_primary_key,
               coalesce((a.attidentity <> '' or pg_get_expr(ad.adbin, a.attrelid) like 'nextval%'), false) as is_identity,
               col_description(a.attrelid, a.attnum) as comment,
               pg_get_expr(ad.adbin, a.attrelid) as default_value,
               cl.relname as table_name
        from pg_class cl
        join pg_namespace n on n.oid = cl.relnamespace
        join pg_attribute a on a.attrelid = cl.oid and a.attnum > 0 and not a.attisdropped
        left join pg_attrdef ad on ad.adrelid = cl.oid and ad.adnum = a.attnum
        left join (
            select ix.indrelid, k.attnum, true as is_pk
            from pg_index ix
            join lateral unnest(ix.indkey) with ordinality as k(attnum, ord) on true
            where ix.indisprimary
        ) pk on pk.indrelid = cl.oid and pk.attnum = a.attnum
        where n.nspname = @schema
          and cl.relkind in ('r', 'p', 'v', 'm')
        order by cl.relname, a.attnum
        """;

    private const string IndexesBatchSql = """
        select t.relname,
               i.relname,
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
        order by t.relname, i.relname, k.ord
        """;

    private const string ForeignKeysBatchSql = """
        select cl.relname,
               con.conname,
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
        order by cl.relname, con.conname, att.attnum
        """;

    /// <inheritdoc />
    async Task<IReadOnlyDictionary<string, IReadOnlyList<ColumnInfo>>> IDbSession.GetColumnsByContainerAsync(
        string container,
        CancellationToken cancellationToken)
    {
        try
        {
            return await ReadColumnsBatchAsync(ColumnsBatchSql, includeGenerated: true, container, cancellationToken);
        }
        catch (PostgresException ex) when (ex.SqlState == "42703")
        {
            return await ReadColumnsBatchAsync(ColumnsBatchSqlLegacy, includeGenerated: false, container, cancellationToken);
        }
    }

    private async Task<IReadOnlyDictionary<string, IReadOnlyList<ColumnInfo>>> ReadColumnsBatchAsync(
        string sql,
        bool includeGenerated,
        string container,
        CancellationToken cancellationToken)
    {
        var map = new Dictionary<string, List<ColumnInfo>>(StringComparer.OrdinalIgnoreCase);
        await using var command = Connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "schema", container);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var table = reader.GetString(includeGenerated ? 9 : 8);
            var column = PostgresCatalogMap.Column(reader, includeGenerated);
            if (!map.TryGetValue(table, out var list))
            {
                list = new List<ColumnInfo>();
                map[table] = list;
            }

            list.Add(column);
        }

        return map.ToDictionary(
            static pair => pair.Key,
            static pair => (IReadOnlyList<ColumnInfo>)pair.Value,
            StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    async Task<IReadOnlyDictionary<string, IReadOnlyList<IndexInfo>>> IDbSession.GetIndexesByContainerAsync(
        string container,
        CancellationToken cancellationToken)
    {
        var rows = new List<(string Table, string Name, bool Unique, bool Primary, string Column)>();
        await using var command = Connection.CreateCommand();
        command.CommandText = IndexesBatchSql;
        AddParameter(command, "schema", container);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add((
                reader.GetString(0),
                reader.GetString(1),
                reader.GetBoolean(2),
                reader.GetBoolean(3),
                reader.GetString(4)));
        }

        return rows
            .GroupBy(static row => row.Table, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                static group => group.Key,
                static group => (IReadOnlyList<IndexInfo>)group
                    .GroupBy(static row => row.Name, StringComparer.Ordinal)
                    .Select(static indexGroup => new IndexInfo(
                        indexGroup.Key,
                        indexGroup.Select(static row => row.Column).ToArray(),
                        indexGroup.First().Unique,
                        indexGroup.First().Primary))
                    .ToArray(),
                StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    async Task<IReadOnlyDictionary<string, IReadOnlyList<ForeignKeyInfo>>> IDbSession.GetForeignKeysByContainerAsync(
        string container,
        CancellationToken cancellationToken)
    {
        var rows = new List<(string Table, string Name, string Column, string RefContainer, string RefTable, string RefColumn)>();
        await using var command = Connection.CreateCommand();
        command.CommandText = ForeignKeysBatchSql;
        AddParameter(command, "schema", container);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add((
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5)));
        }

        return rows
            .GroupBy(static row => row.Table, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                static group => group.Key,
                static group => (IReadOnlyList<ForeignKeyInfo>)group
                    .Select(static row => new ForeignKeyInfo(
                        row.Name,
                        row.Column,
                        row.RefContainer,
                        row.RefTable,
                        row.RefColumn))
                    .ToArray(),
                StringComparer.OrdinalIgnoreCase);
    }
}
