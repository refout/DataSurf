using System.Text.RegularExpressions;

namespace DataSurf.Core.Sql;

/// <summary>
/// 判断查询语句是否含 JOIN 子句：供「为 JOIN 查询启用编辑」与「提交 JOIN 更改前预览 DML」
/// 两个开关共用同一口径；纯词法边界匹配，不做完整语法解析。
/// </summary>
public static class QueryJoinDetector
{
    private static readonly Regex JoinPattern = new(@"\bjoin\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>语句文本里出现独立的 JOIN 关键字即视为联表查询；空语句返回 <see langword="false"/>。</summary>
    public static bool IsJoinQuery(string? sql) =>
        !string.IsNullOrWhiteSpace(sql) && JoinPattern.IsMatch(sql);
}
