using DataSurf.Abstractions;
using DataSurf.Providers.Sql.Common;
using Npgsql;

namespace DataSurf.Providers.Postgres;

/// <summary>
/// PG 会话按容器批量取列 / 索引 / 外键的实现，从主工厂文件拆出以控制单文件行数。
/// 批量失败（老版本缺列报 42703）由调用方按既有降级路径回退。
/// </summary>
internal sealed partial class PostgresSession : RelationalSession
{
    private const string ColumnsBatchSql = """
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
               att.attgenerated::text,
               c.table_name
        from information_schema.columns c
        join pg_namespace n on n.nspname = c.table_schema
        join pg_class cl on cl.relname = c.table_name and cl.relnamespace = n.oid
        join pg_attribute att on att.attrelid = cl.oid and att.attnum = c.ordinal_position
        where c.table_schema = @schema
        order by c.table_name, c.ordinal_position
        """;

    /// <summary>批量列查询的老版本降级：不读 attgenerated，生成状态回未知。</summary>
    private const string ColumnsBatchSqlLegacy = """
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
               c.table_name
        from information_schema.columns c
        where c.table_schema = @schema
        order by c.table_name, c.ordinal_position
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
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<ColumnInfo>>> GetColumnsByContainerAsync(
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
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<IndexInfo>>> GetIndexesByContainerAsync(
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
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<ForeignKeyInfo>>> GetForeignKeysByContainerAsync(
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
