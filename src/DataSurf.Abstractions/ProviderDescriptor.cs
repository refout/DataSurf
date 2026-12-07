namespace DataSurf.Abstractions;

/// <summary>provider 能力位。未声明即不存在，不做模拟。</summary>
[Flags]
public enum Capabilities
{
    /// <summary>未声明任何能力位；界面不提供对应入口。</summary>
    None = 0,

    /// <summary>可执行查询并取回结果集。</summary>
    Query = 1 << 0,

    /// <summary>可读取容器、对象、列等数据库元数据。</summary>
    Metadata = 1 << 1,

    /// <summary>可浏览结构树与对象清单。</summary>
    SchemaBrowse = 1 << 2,

    /// <summary>支持显式事务的开启、提交与回滚。</summary>
    Transactions = 1 << 3,

    /// <summary>服务端强制只读，连接不可执行写入。</summary>
    ServerEnforcedReadOnly = 1 << 4,

    /// <summary>可提供服务器指标与会话活动数据。</summary>
    Metrics = 1 << 5,

    /// <summary>键值型存储，不走关系表与列模型。</summary>
    KeyValue = 1 << 6,

    /// <summary>提供即席命令控制台。</summary>
    CommandConsole = 1 << 7,

    /// <summary>提供类型映射与字面量等方言事实。</summary>
    SqlFacts = 1 << 8,

    /// <summary>可编辑对象结构（表、列、约束）。</summary>
    SchemaEdit = 1 << 9,

    /// <summary>支持批量写入。</summary>
    BulkWrite = 1 << 10,

    /// <summary>可取列统计采样与样例取值。</summary>
    SampleValues = 1 << 11,

    /// <summary>可列出并监控当前会话。</summary>
    SessionMonitor = 1 << 12,
}

/// <summary>provider 的静态说明。所有差异都体现在声明上，不体现在流程上。</summary>
public sealed record ProviderDescriptor(string Id, string DisplayName, Capabilities Capabilities)
{
    /// <summary>判断是否声明了指定能力。</summary>
    /// <param name="capability">待检查的能力位。</param>
    /// <returns>已声明返回 <see langword="true"/>，否则返回 <see langword="false"/>。</returns>
    public bool Has(Capabilities capability) => (Capabilities & capability) == capability;
}

