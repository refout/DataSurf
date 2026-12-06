namespace DataSurf.Core.Connections;

/// <summary>
/// 自定义驱动条目：名称、驱动类名与默认 URL 模板；<see cref="ProviderId"/> 指向能实际开连接的内置方言。
/// </summary>
public sealed record CustomDriver(
    string Id,
    string Name,
    string DriverClass,
    string UrlTemplate,
    string ProviderId);
