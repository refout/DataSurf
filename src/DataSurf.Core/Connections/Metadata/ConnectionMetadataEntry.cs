namespace DataSurf.Core.Connections.Metadata;

/// <summary>
/// 单个连接串关键字的驱动元数据：关键字、官方说明、分类、默认值与只读标记。
/// 说明取自构建期生成物；驱动未提供说明时留空，不编造文案。<see cref="Source"/> 仅手写补表条目填写，
/// 记录说明转录自哪一份官方文档。
/// </summary>
public sealed record ConnectionMetadataEntry(
    string Keyword,
    string Description,
    string Category,
    string Default,
    bool IsReadOnly,
    string Source);
