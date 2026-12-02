using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Npgsql;

namespace EditorProbe;

public static class PgMetadata
{
    private const string ColumnsSql = """
        select c.relname as tbl, a.attname as col
        from pg_class c
        join pg_namespace n on n.oid = c.relnamespace
        join pg_attribute a on a.attrelid = c.oid
        where n.nspname = @schema
          and c.relkind in ('r', 'p', 'v', 'm')
          and a.attnum > 0
          and not a.attisdropped
        order by c.relname, a.attnum
        """;

    /// <summary>
    /// 从真实连接拉一次列元数据，返回“表 → 列”字典与耗时。
    /// 产品里这一步走元数据缓存，不在每次按键时执行。
    /// </summary>
    public static async Task<(Dictionary<string, string[]> Schema, double Millis)> LoadAsync(
        string connectionString,
        string schemaName = "public")
    {
        var sw = Stopwatch.StartNew();
        var map = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        var buffer = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(ColumnsSql, conn);
        cmd.Parameters.AddWithValue("schema", schemaName);
        await using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var table = reader.GetString(0);
            var col = reader.GetString(1);
            if (!buffer.TryGetValue(table, out var list))
            {
                list = new List<string>();
                buffer[table] = list;
            }

            list.Add(col);
        }

        foreach (var pair in buffer)
        {
            map[pair.Key] = pair.Value.ToArray();
        }

        sw.Stop();
        return (map, sw.Elapsed.TotalMilliseconds);
    }
}
