using System.Text;

namespace DataSurf.Core.Schema.Migration;

/// <summary>一份导出的迁移脚本文件内容与元信息。</summary>
public sealed record MigrationScriptFile(
    string Text,
    string SourceDb,
    string TargetDb,
    string ProviderId,
    DateTimeOffset GeneratedAt,
    int Add,
    int Alter,
    int Drop)
{
    /// <summary>脚本正文（不含文件头与事务包裹）。</summary>
    public string Body { get; init; } = string.Empty;
}

/// <summary>
/// 把结构同步计划导出为带事务包裹的迁移脚本：文件头写源 / 目标库、方言、
/// 生成时间与差异摘要；语句按方言事务边界包裹，可指定目标方言。
/// </summary>
public static class MigrationScriptBuilder
{
    /// <summary>
    /// 构建迁移脚本。
    /// </summary>
    /// <param name="sourceDb">源库名（期望结构一侧）。</param>
    /// <param name="targetDb">目标库名（待对齐一侧）。</param>
    /// <param name="providerId">目标方言标识；脚本事务语法按它选择。</param>
    /// <param name="plan">同步计划。</param>
    /// <param name="generatedAt">生成时间；为空取当前时间。</param>
    public static MigrationScriptFile Build(
        string sourceDb,
        string targetDb,
        string providerId,
        Schema.Sync.SchemaSyncPlan plan,
        DateTimeOffset? generatedAt = null)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var provider = (providerId ?? string.Empty).ToLowerInvariant();
        var at = generatedAt ?? DateTimeOffset.Now;
        var body = plan.ToScript();
        var (begin, commit) = TransactionBoundary(provider);

        var header = new StringBuilder();
        header.AppendLine("-- DataSurf 迁移脚本");
        header.AppendLine("-- 源库：" + (string.IsNullOrWhiteSpace(sourceDb) ? "(未指定)" : sourceDb));
        header.AppendLine("-- 目标库：" + (string.IsNullOrWhiteSpace(targetDb) ? "(未指定)" : targetDb));
        header.AppendLine("-- 方言：" + provider);
        header.AppendLine("-- 生成时间：" + at.ToString("yyyy-MM-dd HH:mm:ss zzz", System.Globalization.CultureInfo.InvariantCulture));
        header.AppendLine("-- 差异摘要：ADD " + plan.AddCount + " · ALTER " + plan.AlterCount + " · DROP " + plan.DropCount);
        header.AppendLine();

        var text = header.ToString()
                   + begin + Environment.NewLine
                   + body + Environment.NewLine
                   + commit + Environment.NewLine;

        return new MigrationScriptFile(
            text, sourceDb, targetDb, provider, at, plan.AddCount, plan.AlterCount, plan.DropCount)
        {
            Body = body,
        };
    }

    /// <summary>落盘脚本文件。</summary>
    public static async Task SaveToFileAsync(string path, MigrationScriptFile file, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(file);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllTextAsync(path, file.Text, Encoding.UTF8, cancellationToken);
    }

    private static (string Begin, string Commit) TransactionBoundary(string provider) =>
        provider switch
        {
            "sqlserver" or "mssql" => ("begin transaction;", "commit transaction;"),
            _ => ("begin;", "commit;"),
        };
}
