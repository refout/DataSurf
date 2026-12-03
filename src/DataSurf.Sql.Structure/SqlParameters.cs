namespace DataSurf.Sql.Structure;

public enum SqlParameterStyle
{
    /// <summary>PostgreSQL 的 $1、$2。</summary>
    Positional,

    /// <summary>@name、:name 这类具名参数。</summary>
    Named
}

public sealed record SqlParameter(string Name, SqlParameterStyle Style, int Start, int Length);

/// <summary>
/// 参数占位符扫描：给参数提示打底。
/// 只认 $n、@name、:name 三种；类型转换 :: 与字符串里的冒号不算。
/// </summary>
public static class SqlParameters
{
    public static IReadOnlyList<SqlParameter> Scan(string text)
    {
        var parameters = new List<SqlParameter>();
        if (string.IsNullOrEmpty(text))
        {
            return parameters;
        }

        var tokens = SqlLexer.Tokenize(text);
        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];

            if (token.Kind == SqlTokenKind.Word)
            {
                var word = token.TextOf(text);

                if (word.StartsWith('$') && word.Length > 1)
                {
                    parameters.Add(new SqlParameter(word, SqlParameterStyle.Positional, token.Start, token.Length));
                    continue;
                }

                if (word.StartsWith('@') && word.Length > 1)
                {
                    parameters.Add(new SqlParameter(word, SqlParameterStyle.Named, token.Start, token.Length));
                }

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
