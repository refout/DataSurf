using System.Text.RegularExpressions;

namespace DataSurf.Editor;

/// <summary>一个可跳转占位符：序号、文本区间与默认提示。</summary>
public sealed record SnippetPlaceholder(int Index, int Offset, int Length, string Hint);

/// <summary>展开结果：纯文本、占位符区间列表与初始光标位置。</summary>
public sealed record SnippetExpansion(
    string Text,
    IReadOnlyList<SnippetPlaceholder> Placeholders,
    int CaretOffset);

/// <summary>实时模板：前缀触发，正文里用 <c>${1:默认值}</c> 标占位符。</summary>
public sealed record SqlSnippet(string Prefix, string Title, string Body);

/// <summary>
/// 10 条常用 SQL 模板：<c>sel/ins/upd/del/cte/join/case/tx/idx/fn</c>。
/// 展开只做文本与占位符偏移计算，光标跳转由编辑器侧接 Tab 完成。
/// </summary>
public static class SqlSnippetCatalog
{
    private static readonly Regex PlaceholderPattern = new(
        @"\$\{(\d+):([^}]*)\}",
        RegexOptions.CultureInvariant);

    /// <summary>内置 SQL 模板清单。</summary>
    public static IReadOnlyList<SqlSnippet> All { get; } = new SqlSnippet[]
    {
        new("sel", "Select 查询", "select ${1:column_list}\nfrom ${2:table_name}\nwhere ${3:condition};"),
        new("ins", "Insert 插入", "insert into ${1:table_name} (${2:column_list})\nvalues (${3:values});"),
        new("upd", "Update 更新", "update ${1:table_name}\nset ${2:column} = ${3:value}\nwhere ${4:condition};"),
        new("del", "Delete 删除", "delete from ${1:table_name}\nwhere ${2:condition};"),
        new("cte", "CTE 公用表", "with ${1:cte_name} as (\n    select ${2:column_list}\n    from ${3:table_name}\n)\nselect *\nfrom ${1:cte_name};"),
        new("join", "Join 连接", "select ${1:columns}\nfrom ${2:left_table} l\njoin ${3:right_table} r on r.${4:key} = l.${5:key};"),
        new("case", "Case 分支", "case\n    when ${1:condition} then ${2:result}\n    else ${3:fallback}\nend"),
        new("tx", "事务块", "begin;\n${1:statement}\ncommit;"),
        new("idx", "Create Index", "create index ${1:index_name}\non ${2:table_name} (${3:column_name});"),
        new("fn", "Create Function", "create or replace function ${1:function_name}(${2:args})\nreturns ${3:return_type}\nlanguage sql\nas $$\n    ${4:body}\n$$;"),
    };

    /// <summary>按当前输入的词匹配模板前缀；大小写不敏感，无命中返回空。</summary>
    public static SqlSnippet? MatchPrefix(string word) =>
        All.FirstOrDefault(snippet => snippet.Prefix.Equals(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>展开模板：占位符替换为默认值，返回各占位符在结果文本中的区间。</summary>
    public static SnippetExpansion Expand(SqlSnippet snippet)
    {
        var placeholders = new List<SnippetPlaceholder>();
        var offset = 0;
        var builder = new System.Text.StringBuilder();

        foreach (Match match in PlaceholderPattern.Matches(snippet.Body))
        {
            builder.Append(snippet.Body, offset, match.Index - offset);
            var index = int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            var hint = match.Groups[2].Value;
            var placeholderOffset = builder.Length;
            builder.Append(hint);
            placeholders.Add(new SnippetPlaceholder(index, placeholderOffset, hint.Length, hint));
            offset = match.Index + match.Length;
        }

        builder.Append(snippet.Body, offset, snippet.Body.Length - offset);
        var caret = placeholders.Count > 0 ? placeholders[0].Offset : builder.Length;
        return new SnippetExpansion(builder.ToString(), placeholders, caret);
    }
}
