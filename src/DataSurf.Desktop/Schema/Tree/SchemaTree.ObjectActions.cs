using DataSurf.Abstractions;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema.Tree;

/// <summary>
/// 对象/容器节点的本地动作：连接摘要复制、元数据预取、本地缓存丢弃与对象查询入控制台。
/// 这些动作只依赖会话只读接口与树本地状态，不改库结构；结构改写字段仍走 Shell 注入回调。
/// </summary>
internal sealed partial class SchemaTree
{
    /// <summary>装配数据源摘要文本：名称、提供方与连接串；口令段先抹掉再上剪贴板。</summary>
    internal static string BuildConnectionSummary(SavedConnection saved)
    {
        var safe = RedactSecret(saved.ConnectionString);
        return saved.Name + " · " + saved.ProviderId + " · " + safe;
    }

    /// <summary>连接串里的口令类键值只留键名，避免凭据进剪贴板或日志。</summary>
    internal static string RedactSecret(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return string.Empty;
        }

        // 连接串按分号或逗号拆分；键值对里的 password/pwd/secret 段替换成占位符。
        var parts = connectionString.Split([';', ','], StringSplitOptions.RemoveEmptyEntries);
        var scrubbed = parts.Select(static part =>
        {
            var eq = part.IndexOf('=');
            if (eq <= 0)
            {
                return part.Trim();
            }

            var key = part[..eq].Trim();
            if (key.Equals("password", StringComparison.OrdinalIgnoreCase)
                || key.Equals("pwd", StringComparison.OrdinalIgnoreCase)
                || key.Equals("secret", StringComparison.OrdinalIgnoreCase))
            {
                return key + "=***";
            }

            return part.Trim();
        });
        return string.Join("; ", scrubbed);
    }

    /// <summary>预取当前模式的对象元数据：遍历一次对象清单并按类型计数，不展开树节点。</summary>
    internal async Task<int> PrefetchContainerAsync(ContainerInfo container, IDbSession session)
    {
        IReadOnlyList<DbObject> objects;
        try
        {
            objects = await session.GetObjectsAsync(container.Name, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            _report("预取 " + container.Name + " 失败：" + ex.Message);
            return 0;
        }

        var counts = SchemaActions.CountByKind(objects.Select(static o => o.Kind));
        var detail = string.Join(" ", counts.Select(static pair => pair.Key + ":" + pair.Value));
        _report("已预取 " + container.Name + "：" + objects.Count + " 个对象（" + detail + "）");
        return objects.Count;
    }

    /// <summary>丢弃树里已加载的子节点缓存：对象节点清空子项，分组一并清掉，不触发重连。</summary>
    internal void DiscardLoadedCache()
    {
        DiscardChildrenCache(_view.Items);
        ApplyFilter(string.Empty);
    }

    /// <summary>把对象的查询语句送入新控制台页：复用 DDL 入控制台的同一通道，正文换成 SELECT。</summary>
    internal void OpenObjectQueryInConsole(ObjectRef reference, IDbSession session)
    {
        if (_openDdlInConsole is null)
        {
            _report("当前外壳未接入控制台打开入口");
            return;
        }

        var target = SchemaActions.QuoteQualified(session.Dialect, reference.Container, reference.Name);
        _openDdlInConsole("select * from " + target + ";");
        _report("查询语句已放入新标签页：" + reference.Name);
    }
}
