namespace DataSurf.Core.Connections;

/// <summary>
/// 从本地路径、JDBC URL 或选中文本推导出的新建数据源草稿。
/// 草稿只携带解析结果，不落盘；保存由上层走 <see cref="ConnectionStore"/>。
/// </summary>
public sealed record DataSourceBlueprint(
    string ProviderId,
    string Name,
    string ConnectionString,
    string? Host = null,
    int? Port = null,
    string? Database = null,
    string? Username = null,
    string Source = "manual");
