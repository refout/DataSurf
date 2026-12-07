using DataSurf.Abstractions;

namespace DataSurf.Core.Schema.Diff;

/// <summary>
/// 结构树浏览动作的纯文本装配：方言引号、去引号、例程调用语句。
/// 涉及标识符与 SQL 的部分一律走 <see cref="ISqlDialect"/>，桌面层不写死引号字符。
/// </summary>
public static class SchemaActions
{
    /// <summary>方言引号包裹的限定名：schema.name；schema 为空时只包对象名。</summary>
    public static string QuoteQualified(ISqlDialect dialect, string container, string name)
    {
        ArgumentNullException.ThrowIfNull(dialect);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var quotedName = dialect.Quote(name);
        return string.IsNullOrWhiteSpace(container)
            ? quotedName
            : dialect.Quote(container) + "." + quotedName;
    }

    /// <summary>
    /// 去掉标识符两端的成对引号（双引号、反引号、方括号），内部重复引号折回一个；
    /// 两端不是配对引号时按原样返回。
    /// </summary>
    public static string Unquote(string identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier))
        {
            return identifier ?? string.Empty;
        }

        var text = identifier.Trim();
        if (!text.Contains('.'))
        {
            return UnquotePart(text);
        }

        return string.Join(".", text.Split('.').Select(UnquotePart));
    }

    private static string UnquotePart(string part)
    {
        if (part.Length >= 2 && part[0] == '"' && part[^1] == '"')
        {
            return part[1..^1].Replace("\"\"", "\"");
        }

        if (part.Length >= 2 && part[0] == '`' && part[^1] == '`')
        {
            return part[1..^1].Replace("``", "`");
        }

        if (part.Length >= 2 && part[0] == '[' && part[^1] == ']')
        {
            return part[1..^1].Replace("]]", "]");
        }

        return part;
    }

    /// <summary>
    /// 例程调用语句：函数生成 select 表达式，过程生成 call。参数元数据不在会话契约里，
    /// 先留空括号，落到查询页后由调用方补实参。
    /// </summary>
    public static string RoutineCall(ISqlDialect dialect, string container, string name, string kind)
    {
        var qualified = QuoteQualified(dialect, container, name);
        var isProcedure = kind.Equals("procedure", StringComparison.OrdinalIgnoreCase);
        return isProcedure ? "call " + qualified + "();" : "select " + qualified + "();";
    }

    /// <summary>
    /// 复制表的 CTAS 脚本：空表只搬结构（where 1=0），含数据连行一起复制。
    /// 只生成语句落到编辑器，不在动作里直接建表。
    /// </summary>
    public static string CopyTableAs(
        ISqlDialect dialect,
        string container,
        string source,
        string target,
        bool withData)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(target);
        var sourceQualified = QuoteQualified(dialect, container, source);
        var targetQualified = QuoteQualified(dialect, container, target);
        var body = "create table " + targetQualified + " as select * from " + sourceQualified;
        return withData ? body + ";" : body + " where 1=0;";
    }

    /// <summary>按对象类型计数；输入是一组类型名，返回忽略大小写的有序分组。</summary>
    public static IReadOnlyDictionary<string, int> CountByKind(IEnumerable<string> kinds)
    {
        ArgumentNullException.ThrowIfNull(kinds);
        return kinds
            .GroupBy(static kind => kind, StringComparer.OrdinalIgnoreCase)
            .OrderBy(static group => group.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(static group => group.Key, static group => group.Count(), StringComparer.OrdinalIgnoreCase);
    }
}
