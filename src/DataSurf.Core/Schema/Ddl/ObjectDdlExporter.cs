using DataSurf.Abstractions;
using DataSurf.Core.Schema.Model;

namespace DataSurf.Core.Schema.Ddl;

/// <summary>一条对象的完整 DDL 导出结果。</summary>
/// <param name="Kind">对象类型（table/view/function/procedure/trigger/type/sequence/index）。</param>
/// <param name="QualifiedName">方言引号包裹的限定名。</param>
/// <param name="Ddl">可执行的 CREATE 全文；取不到为 null。</param>
/// <param name="Executable">该 DDL 是否可在目标库直接执行。</param>
/// <param name="Note">口径说明：元数据还原 / 服务器原文 / 不支持目录。</param>
public sealed record ExportedDdl(string Kind, string QualifiedName, string? Ddl, bool Executable, string Note);

/// <summary>
/// 完整 DDL 导出：表由列元数据还原 CREATE TABLE；视图 / 例程 / 触发器 / 类型 / 索引 / 序列
/// 先走服务器原文目录（<see cref="SchemaDefinition"/>），目录不覆盖时如实留空，不拼假 SQL。
/// </summary>
public static class ObjectDdlExporter
{
    /// <summary>导出单个对象的完整 DDL。</summary>
    public static async Task<ExportedDdl> ExportAsync(
        IDbSession session,
        DbObject obj,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(obj);

        var dialect = session.Dialect;
        var qualified = dialect.Id.Equals("sqlite", StringComparison.OrdinalIgnoreCase)
            ? dialect.Quote(obj.Name)
            : dialect.Quote(obj.Schema) + "." + dialect.Quote(obj.Name);
        var kind = obj.Kind.ToLowerInvariant();

        if (kind.Equals("table", StringComparison.OrdinalIgnoreCase))
        {
            return await ExportTableAsync(session, obj, qualified, cancellationToken);
        }

        string? definition;
        try
        {
            definition = await SchemaDefinition.GetAsync(session, obj.Schema, obj.Name, obj.Kind, cancellationToken);
        }
        catch (ProviderException ex)
        {
            return new ExportedDdl(obj.Kind, qualified, null, false, "目录查询失败：" + ex.Message);
        }

        if (string.IsNullOrWhiteSpace(definition))
        {
            return new ExportedDdl(obj.Kind, qualified, null, false, "该方言未提供此对象类型的定义目录");
        }

        return new ExportedDdl(obj.Kind, qualified, definition.Trim(), true, "服务器原文定义");
    }

    /// <summary>批量导出；只保留拿到 DDL 的条目，供批量导出 DDL 动作消费。</summary>
    public static async Task<IReadOnlyList<ExportedDdl>> ExportBatchAsync(
        IDbSession session,
        IEnumerable<DbObject> objects,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(objects);

        var results = new List<ExportedDdl>();
        foreach (var obj in objects)
        {
            var exported = await ExportAsync(session, obj, cancellationToken);
            if (!string.IsNullOrWhiteSpace(exported.Ddl))
            {
                results.Add(exported);
            }
        }

        return results;
    }

    private static async Task<ExportedDdl> ExportTableAsync(
        IDbSession session,
        DbObject obj,
        string qualified,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ColumnInfo> columns;
        try
        {
            columns = await session.GetColumnsAsync(obj.Schema, obj.Name, cancellationToken);
        }
        catch (ProviderException ex)
        {
            return new ExportedDdl(obj.Kind, qualified, null, false, "读取列元数据失败：" + ex.Message);
        }

        if (columns.Count == 0)
        {
            return new ExportedDdl(obj.Kind, qualified, null, false, "没有列元数据，无法还原建表语句");
        }

        var qualifySchema = !session.Dialect.Id.Equals("sqlite", StringComparison.OrdinalIgnoreCase);
        var ddl = TableDdlGenerator.CreateTable(obj.Schema, obj.Name, columns, session.Dialect, qualifySchema);
        return new ExportedDdl(obj.Kind, qualified, ddl, true, "由列元数据还原的建表语句");
    }
}
