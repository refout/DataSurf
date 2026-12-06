namespace DataSurf.Abstractions;

/// <summary>provider 能力位。未声明即不存在，不做模拟。</summary>
[Flags]
public enum Capabilities
{
    None = 0,
    Query = 1 << 0,
    Metadata = 1 << 1,
    SchemaBrowse = 1 << 2,
    Transactions = 1 << 3,
    ServerEnforcedReadOnly = 1 << 4,
    Metrics = 1 << 5,
    KeyValue = 1 << 6,
    CommandConsole = 1 << 7,
    SqlFacts = 1 << 8,
    SchemaEdit = 1 << 9,
    BulkWrite = 1 << 10,
    SampleValues = 1 << 11,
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

