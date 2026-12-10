namespace DataSurf.Sql.Structure;

/// <summary>参数占位符风格。</summary>
public enum SqlParameterStyle
{
    /// <summary>PostgreSQL 的 $1、$2。</summary>
    Positional,

    /// <summary>@name、:name 这类具名参数。</summary>
    Named
}

/// <summary>一个识别出的参数占位符。</summary>
/// <param name="Name">占位符文本；问号占位符用序号字符串。</param>
/// <param name="Style">参数风格，位置式或具名。</param>
/// <param name="Start">占位符在原文中的起始偏移。</param>
/// <param name="Length">占位符长度。</param>
public sealed record SqlParameter(string Name, SqlParameterStyle Style, int Start, int Length);

/// <summary>
/// 参数占位符扫描：给参数提示与参数面板打底。
/// 认 $n、@name、:name、? 四种；类型转换 :: 、字符串与注释里的符号不算。
/// </summary>
public static class SqlParameters
{
    /// <summary>扫描文本里的 $n、@name、:name、? 四类占位符；类型转换 :: 与字符串、注释内的符号不计。</summary>
    /// <param name="text">待扫描的 SQL 文本。</param>
    /// <returns>按原文顺序排列的参数清单。</returns>
    public static IReadOnlyList<SqlParameter> Scan(string text)
    {
        var parameters = new List<SqlParameter>();
        if (string.IsNullOrEmpty(text))
        {
            return parameters;
        }

        var tokens = SqlLexer.Tokenize(text);
        var position = 0;
        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];

            if (token.Kind == SqlTokenKind.Word)
            {
                var word = token.TextOf(text);

                if (word.StartsWith('$') && word.Length > 1)
                {
                    parameters.Add(new SqlParameter(word, SqlParameterStyle.Positional, token.Start, token.Length));
                    position++;
                    continue;
                }

                if (word.StartsWith('@') && word.Length > 1)
                {
                    parameters.Add(new SqlParameter(word, SqlParameterStyle.Named, token.Start, token.Length));
                }

                continue;
            }

            // 问号按出现顺序编号，名字就用序号
            if (token.Kind == SqlTokenKind.Punctuation && text[token.Start] == '?')
            {
                position++;
                parameters.Add(new SqlParameter(position.ToString(), SqlParameterStyle.Positional, token.Start, token.Length));
                continue;
            }

            if (token.Kind != SqlTokenKind.Punctuation || text[token.Start] != ':')
            {
                continue;
            }

            // :: 是类型转换
            if (i > 0 && tokens[i - 1].Kind == SqlTokenKind.Punctuation && text[tokens[i - 1].Start] == ':')
            {
                continue;
            }

            if (i + 1 >= tokens.Count || tokens[i + 1].Kind != SqlTokenKind.Word)
            {
                continue;
            }

            var next = tokens[i + 1];
            if (next.Start != token.Start + 1)
            {
                continue;
            }

            parameters.Add(new SqlParameter(
                next.TextOf(text),
                SqlParameterStyle.Named,
                token.Start,
                next.Length + 1));
        }

        return parameters;
    }
}
