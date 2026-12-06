using DataSurf.Abstractions;
using DataSurf.Core;

namespace DataSurf.Desktop.Schema.Ddl;

/// <summary>
/// 模型生命周期命令：按内省级别重新抓取快照、遗忘内存模型。
/// 取数深度由 <see cref="SchemaSnapshot.LoadAsync(IDbSession, string, IntrospectionLevel, int, CancellationToken)"/>
/// 按级别分支：Level1 只取对象名，Level2 追加列，Level3 再追加索引与外键。
/// </summary>
internal static class ModelLifecycleCommands
{
    /// <summary>按当前内省级别重新抓取一个容器的模型快照。</summary>
    public static Task<SchemaSnapshot> ReloadSnapshotAsync(
        IDbSession session,
        string container,
        IntrospectionLevel level,
        CancellationToken cancellationToken = default,
        IntrospectionLevel? inheritedDefault = null) =>
        SchemaSnapshot.LoadAsync(
            session,
            container,
            level,
            cancellationToken: cancellationToken,
            inheritedDefault: inheritedDefault);

    /// <summary>级别文案：面板与状态栏共用同一口径。</summary>
    public static string Describe(IntrospectionLevel level) => level switch
    {
        IntrospectionLevel.Auto => "自动（完整内省）",
        IntrospectionLevel.Inherited => "继承上一级",
        IntrospectionLevel.Level1 => "级别 1 · 仅对象名",
        IntrospectionLevel.Level2 => "级别 2 · 对象 + 列",
        IntrospectionLevel.Level3 => "级别 3 · 对象 + 列 + 索引 / 外键",
        _ => level.ToString(),
    };
}
