using System.Text.RegularExpressions;

namespace DataSurf.Core.Schema.Usage;

/// <summary>命中访问口径：未标注 / 读访问 / 写访问。</summary>
public enum UsageAccess
{
    /// <summary>语句类型无法判定（目录依赖桩条目等）。</summary>
    Unknown,

    /// <summary>SELECT/FROM/JOIN/WHERE 等读取语句里的引用。</summary>
    Read,

    /// <summary>INSERT/UPDATE/DELETE/MERGE 等写入语句里的引用。</summary>
    Write,
}

/// <summary>
/// 命中行级分类：注释 / 导入子句 / 读写访问 / 生成对象的纯文本判定，
/// 不连库、不解析 SQL 语义，供过滤与分组复用。
/// </summary>
internal static class UsageClassifier
{
    private static readonly Regex WriteStatement = new(
        @"\b(UPDATE|INSERT|DELETE|REPLACE|MERGE)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ReadStatement = new(
        @"\b(SELECT|FROM|WHERE|JOIN|LEFT|RIGHT|INNER|ON|GROUP|ORDER|HAVING|VALUES|USING)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ImportClause = new(
        @"\b(IMPORT|LOAD|INCLUDE|NAMESPACE|USING)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>整行是否为 SQL 注释（行首 -- 或 /*）。</summary>
    public static bool IsCommentLine(string line)
    {
        var trimmed = line.TrimStart();
        return trimmed.StartsWith("--", StringComparison.Ordinal)
            || trimmed.StartsWith("/*", StringComparison.Ordinal);
    }

    /// <summary>命中片段是否落在行尾注释里（-- 之后）。</summary>
    public static bool IsCommentHit(string line, UsageTextSpan firstSpan)
    {
        var dash = line.IndexOf("--", StringComparison.Ordinal);
        return dash >= 0 && firstSpan.Start > dash;
    }

    /// <summary>行是否属于导入 / 引用声明子句。</summary>
    public static bool IsImportLine(string line) => ImportClause.IsMatch(line);

    /// <summary>按语句关键字判定读 / 写访问；无法判定为 <see cref="UsageAccess.Unknown"/>。</summary>
    public static UsageAccess ClassifyAccess(string line)
    {
        if (WriteStatement.IsMatch(line))
        {
            return UsageAccess.Write;
        }

        if (ReadStatement.IsMatch(line))
        {
            return UsageAccess.Read;
        }

        return UsageAccess.Unknown;
    }

    /// <summary>
    /// 是否数据库自动生成对象：索引 / 触发器 / 约束 / 规则，
    /// 或对象定义正文里带 <c>-- generated</c> 标记。
    /// </summary>
    public static bool IsGeneratedObject(string kind, string? definition)
    {
        if (kind.Equals("index", StringComparison.OrdinalIgnoreCase)
            || kind.Equals("trigger", StringComparison.OrdinalIgnoreCase)
            || kind.Equals("constraint", StringComparison.OrdinalIgnoreCase)
            || kind.Equals("rule", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return definition?.Contains("-- generated", StringComparison.OrdinalIgnoreCase) == true;
    }
}
