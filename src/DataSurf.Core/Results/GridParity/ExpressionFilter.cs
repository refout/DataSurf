using System.Globalization;
using System.Text.RegularExpressions;
using DataSurf.Abstractions;

namespace DataSurf.Core.Results.GridParity;

/// <summary>本地结果集筛选谓词的比较运算符（大小写不敏感语法）。</summary>
public enum PredicateOperator
{
    /// <summary>等值（大小写不敏感）。</summary>
    Equal,

    /// <summary>不等值。</summary>
    NotEqual,

    /// <summary>大于。</summary>
    Greater,

    /// <summary>大于等于。</summary>
    GreaterOrEqual,

    /// <summary>小于。</summary>
    Less,

    /// <summary>小于等于。</summary>
    LessOrEqual,

    /// <summary>模式匹配，支持 <c>%</c> 与 <c>_</c>。</summary>
    Like,

    /// <summary>模式取反。</summary>
    NotLike,

    /// <summary>列值为空。</summary>
    IsNull,

    /// <summary>列值非空。</summary>
    IsNotNull,
}

/// <summary>单个「列 运算符 值」条件；<paramref name="Literal"/> 对 IS NULL / IS NOT NULL 为 null。</summary>
/// <param name="ColumnIndex">命中列在结果集中的序号。</param>
/// <param name="Operator">比较运算符。</param>
/// <param name="Literal">右侧字面量（已去掉引号）。</param>
public sealed record PredicateCondition(int ColumnIndex, PredicateOperator Operator, string? Literal);

/// <summary>一个条件与上一条件的连接词；首条件的 <paramref name="IsAnd"/> 不参与计算。</summary>
/// <param name="IsAnd">true 为 AND，false 为 OR。</param>
/// <param name="Condition">本条条件。</param>
public sealed record PredicateClause(bool IsAnd, PredicateCondition Condition);

/// <summary>解析后的筛选表达式：是否为谓词形态、是否有效、条件链。</summary>
/// <param name="IsPredicate">true 表示输入命中「列 运算符 值」语法，按谓词过滤；false 退回整行子串匹配。</param>
/// <param name="IsValid">true 表示语法可解析；false 表示形似谓词但列名不存在或语法残缺，整条不匹配。</param>
/// <param name="Clauses">条件链（左结合，不支持括号与 NOT 优先级）。</param>
public sealed record PredicateExpression(bool IsPredicate, bool IsValid, IReadOnlyList<PredicateClause> Clauses)
{
    /// <summary>非谓词输入（走既有整行子串匹配）的空表达式。</summary>
    public static PredicateExpression NonPredicate { get; } =
        new(false, true, Array.Empty<PredicateClause>());
}

/// <summary>本地筛选补全所处的语法位置，决定弹出列名、运算符还是不弹候选。</summary>
public enum FilterCompletionPosition
{
    /// <summary>正在录入列名：弹当前结果集列名候选。</summary>
    Column,

    /// <summary>列名已录完、待录运算符：弹运算符候选。</summary>
    Operator,

    /// <summary>运算符之后录值：值域未知，不出补全。</summary>
    Value,
}

/// <summary>
/// 本地结果集谓词筛选：解析「列 运算符 值」与 AND / OR 组合，全部在客户端结果集上计算，不下推 SQL。
/// 不支持括号、NOT 优先级、函数与聚合；列名不存在时整条视为不匹配，不退化为子串匹配。
/// </summary>
public static class ExpressionFilter
{
    /// <summary>解析筛选输入；非谓词输入返回 <see cref="PredicateExpression.NonPredicate"/>，由调用方走旧子串路径。</summary>
    /// <param name="text">筛选框原文。</param>
    /// <param name="columns">当前结果集列。</param>
    /// <returns>解析后的表达式。</returns>
    public static PredicateExpression Parse(string? text, IReadOnlyList<ColumnInfo> columns)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return PredicateExpression.NonPredicate;
        }

        var tokens = Tokenize(text);
        if (tokens.Count == 0)
        {
            return PredicateExpression.NonPredicate;
        }

        var parser = new Parser(tokens, columns);
        return parser.Parse();
    }

    /// <summary>判断一行是否命中表达式；非谓词表达式由调用方走子串路径。</summary>
    /// <param name="expression">已解析表达式。</param>
    /// <param name="columns">当前结果集列。</param>
    /// <param name="row">当前行值。</param>
    /// <returns>命中返回 true；无效谓词返回 false。</returns>
    public static bool Matches(PredicateExpression expression, IReadOnlyList<ColumnInfo> columns, object?[] row)
    {
        if (!expression.IsPredicate || !expression.IsValid)
        {
            return false;
        }

        var matched = false;
        var first = true;
        foreach (var clause in expression.Clauses)
        {
            var condition = Evaluate(clause.Condition, columns, row);
            matched = first ? condition : (clause.IsAnd ? matched && condition : matched || condition);
            first = false;
        }

        return matched;
    }

    /// <summary>
    /// 按当前录入文本判断补全位置：列名位弹列名、列后弹运算符、运算符之后（值域）不弹候选。
    /// </summary>
    /// <param name="text">筛选框原文。</param>
    /// <param name="columns">当前结果集列名。</param>
    /// <returns>补全位置。</returns>
    public static FilterCompletionPosition DetectCompletionPosition(string? text, IReadOnlyList<string> columns)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return FilterCompletionPosition.Column;
        }

        var tokens = Tokenize(text);
        var lastConnector = -1;
        for (var i = 0; i < tokens.Count; i++)
        {
            if (tokens[i].Kind is TokenKind.And or TokenKind.Or)
            {
                lastConnector = i;
            }
        }

        var fragmentStart = lastConnector + 1;
        var fragmentCount = tokens.Count - fragmentStart;
        if (fragmentCount == 0)
        {
            return FilterCompletionPosition.Column;
        }

        var first = tokens[fragmentStart].Text;
        var knownColumn = false;
        foreach (var column in columns)
        {
            if (string.Equals(column, first, StringComparison.OrdinalIgnoreCase))
            {
                knownColumn = true;
                break;
            }
        }

        if (!knownColumn)
        {
            return FilterCompletionPosition.Column;
        }

        return fragmentCount == 1 ? FilterCompletionPosition.Operator : FilterCompletionPosition.Value;
    }

    private static bool Evaluate(PredicateCondition condition, IReadOnlyList<ColumnInfo> columns, object?[] row)
    {
        if (condition.ColumnIndex < 0 || condition.ColumnIndex >= row.Length)
        {
            return false;
        }

        var cell = row[condition.ColumnIndex];
        if (condition.Operator is PredicateOperator.IsNull)
        {
            return cell is null || cell is DBNull;
        }

        if (condition.Operator is PredicateOperator.IsNotNull)
        {
            return cell is not null && cell is not DBNull;
        }

        var literal = condition.Literal ?? string.Empty;
        var column = condition.ColumnIndex < columns.Count ? columns[condition.ColumnIndex] : null;
        var kind = Classify(column?.TypeName);
        var cellText = cell is null ? string.Empty : cell.ToString() ?? string.Empty;

        return kind switch
        {
            ColumnKind.Numeric => CompareNumeric(cellText, literal, condition.Operator),
            ColumnKind.DateTime => CompareDateTime(cellText, literal, condition.Operator),
            ColumnKind.Boolean => CompareBoolean(cellText, literal, condition.Operator),
            _ => CompareText(cellText, literal, condition.Operator),
        };
    }

    private static bool CompareNumeric(string cell, string literal, PredicateOperator op)
    {
        var cellNumber = TryDecimal(cell);
        var literalNumber = TryDecimal(literal);
        if (cellNumber is null || literalNumber is null)
        {
            return CompareText(cell, literal, op);
        }

        var cmp = cellNumber.Value.CompareTo(literalNumber.Value);
        return ApplyOrder(op, cmp);
    }

    private static bool CompareDateTime(string cell, string literal, PredicateOperator op)
    {
        if (!DateTime.TryParse(cell, CultureInfo.InvariantCulture, DateTimeStyles.None, out var cellTime)
            || !DateTime.TryParse(literal, CultureInfo.InvariantCulture, DateTimeStyles.None, out var literalTime))
        {
            return CompareText(cell, literal, op);
        }

        var cmp = cellTime.CompareTo(literalTime);
        return ApplyOrder(op, cmp);
    }

    private static bool CompareBoolean(string cell, string literal, PredicateOperator op)
    {
        if (!TryBoolean(cell, out var cellBool) || !TryBoolean(literal, out var literalBool))
        {
            return CompareText(cell, literal, op);
        }

        var equals = cellBool == literalBool;
        return op is PredicateOperator.Equal ? equals : !equals;
    }

    private static bool CompareText(string cell, string literal, PredicateOperator op)
    {
        var like = op is PredicateOperator.Like or PredicateOperator.NotLike;
        var matchesLike = like
            && new Regex(BuildLikeRegex(literal), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).IsMatch(cell);
        return op switch
        {
            PredicateOperator.Equal => string.Equals(cell, literal, StringComparison.OrdinalIgnoreCase),
            PredicateOperator.NotEqual => !string.Equals(cell, literal, StringComparison.OrdinalIgnoreCase),
            PredicateOperator.Greater => string.Compare(cell, literal, StringComparison.OrdinalIgnoreCase) > 0,
            PredicateOperator.GreaterOrEqual => string.Compare(cell, literal, StringComparison.OrdinalIgnoreCase) >= 0,
            PredicateOperator.Less => string.Compare(cell, literal, StringComparison.OrdinalIgnoreCase) < 0,
            PredicateOperator.LessOrEqual => string.Compare(cell, literal, StringComparison.OrdinalIgnoreCase) <= 0,
            PredicateOperator.Like => matchesLike,
            PredicateOperator.NotLike => !matchesLike,
            _ => false,
        };
    }

    private static bool ApplyOrder(PredicateOperator op, int cmp) => op switch
    {
        PredicateOperator.Greater => cmp > 0,
        PredicateOperator.GreaterOrEqual => cmp >= 0,
        PredicateOperator.Less => cmp < 0,
        PredicateOperator.LessOrEqual => cmp <= 0,
        PredicateOperator.Equal => cmp == 0,
        PredicateOperator.NotEqual => cmp != 0,
        _ => false,
    };

    private static decimal? TryDecimal(string value) =>
        decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static bool TryBoolean(string value, out bool result)
    {
        var normalized = value.Trim().ToLowerInvariant();
        if (normalized is "true" or "1" or "yes" or "on")
        {
            result = true;
            return true;
        }

        if (normalized is "false" or "0" or "no" or "off")
        {
            result = false;
            return true;
        }

        result = false;
        return false;
    }

    private static ColumnKind Classify(string? typeName)
    {
        if (string.IsNullOrWhiteSpace(typeName))
        {
            return ColumnKind.Text;
        }

        var kind = typeName.ToLowerInvariant();
        if (kind.Contains("bool") || kind.Contains("bit"))
        {
            return ColumnKind.Boolean;
        }

        if (kind.Contains("date") || kind.Contains("time") || kind.Contains("timestamp"))
        {
            return ColumnKind.DateTime;
        }

        if (kind.Contains("int") || kind.Contains("decimal") || kind.Contains("numeric") || kind.Contains("float")
            || kind.Contains("double") || kind.Contains("real") || kind.Contains("money") || kind.Contains("serial")
            || kind.Contains("byte"))
        {
            return ColumnKind.Numeric;
        }

        return ColumnKind.Text;
    }

    private static string BuildLikeRegex(string literal)
    {
        var escaped = Regex.Escape(literal);
        return "^" + escaped.Replace("%", ".*").Replace("_", ".") + "$";
    }

    private enum ColumnKind
    {
        Text,
        Numeric,
        DateTime,
        Boolean,
    }

    private enum TokenKind
    {
        Word,
        Symbol,
        And,
        Or,
        Like,
        NotLike,
        IsNull,
        IsNotNull,
    }

    private sealed record Token(TokenKind Kind, string Text);

    private static List<Token> Tokenize(string text)
    {
        var tokens = new List<Token>();
        var index = 0;
        while (index < text.Length)
        {
            var ch = text[index];
            if (char.IsWhiteSpace(ch))
            {
                index++;
                continue;
            }

            if (ch is '\'' or '"')
            {
                var quote = ch;
                var start = index + 1;
                var end = start;
                while (end < text.Length && text[end] != quote)
                {
                    end++;
                }

                tokens.Add(new Token(TokenKind.Word, text[start..end]));
                index = end < text.Length ? end + 1 : end;
                continue;
            }

            if (ch is '=' or '>' or '<' or '!')
            {
                var symbol = ReadSymbol(text, ref index);
                tokens.Add(new Token(TokenKind.Symbol, symbol));
                continue;
            }

            var word = ReadWord(text, ref index);
            var keyword = word.ToLowerInvariant();
            if (keyword is "is" or "not")
            {
                SkipSpaces(text, ref index);
                var next = ReadWord(text, ref index);
                var nextKeyword = next.ToLowerInvariant();
                if (keyword == "is" && nextKeyword == "null")
                {
                    tokens.Add(new Token(TokenKind.IsNull, "IS NULL"));
                    continue;
                }

                if (keyword == "is" && nextKeyword == "not")
                {
                    SkipSpaces(text, ref index);
                    var last = ReadWord(text, ref index);
                    if (last.ToLowerInvariant() == "null")
                    {
                        tokens.Add(new Token(TokenKind.IsNotNull, "IS NOT NULL"));
                        continue;
                    }
                }

                if (keyword == "not" && nextKeyword == "like")
                {
                    tokens.Add(new Token(TokenKind.NotLike, "NOT LIKE"));
                    continue;
                }

                tokens.Add(new Token(TokenKind.Word, word));
                tokens.Add(new Token(TokenKind.Word, next));
                continue;
            }

            var kind = keyword switch
            {
                "and" => TokenKind.And,
                "or" => TokenKind.Or,
                "like" => TokenKind.Like,
                _ => TokenKind.Word,
            };
            tokens.Add(new Token(kind, word));
        }

        return tokens;
    }

    private static string ReadSymbol(string text, ref int index)
    {
        var first = text[index];
        if (index + 1 < text.Length)
        {
            var pair = $"{first}{text[index + 1]}";
            if (pair is "!=" or "<>" or ">=" or "<=")
            {
                index += 2;
                return pair;
            }
        }

        index++;
        return first.ToString();
    }

    private static void SkipSpaces(string text, ref int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }
    }

    private static string ReadWord(string text, ref int index)
    {
        var start = index;
        while (index < text.Length)
        {
            var ch = text[index];
            if (char.IsWhiteSpace(ch) || ch is '\'' or '"' or '=' or '>' or '<' or '!')
            {
                break;
            }

            index++;
        }

        return text[start..index];
    }

    private sealed class Parser
    {
        private readonly List<Token> _tokens;
        private readonly IReadOnlyList<ColumnInfo> _columns;
        private int _position;

        internal Parser(List<Token> tokens, IReadOnlyList<ColumnInfo> columns)
        {
            _tokens = tokens;
            _columns = columns;
        }

        internal PredicateExpression Parse()
        {
            var clauses = new List<PredicateClause>();
            var isAnd = true;

            while (_position < _tokens.Count)
            {
                if (_position >= _tokens.Count || _tokens[_position].Kind != TokenKind.Word)
                {
                    return Invalid();
                }

                var name = _tokens[_position].Text;
                var columnIndex = ResolveColumn(name);
                _position++;

                if (_position >= _tokens.Count)
                {
                    // 只有一个词、没有结构化运算符：整条按旧整行子串路径处理。
                    return PredicateExpression.NonPredicate;
                }

                var opToken = _tokens[_position];
                PredicateCondition? condition = opToken.Kind switch
                {
                    TokenKind.IsNull => new PredicateCondition(columnIndex, PredicateOperator.IsNull, null),
                    TokenKind.IsNotNull => new PredicateCondition(columnIndex, PredicateOperator.IsNotNull, null),
                    TokenKind.Like => FinishValue(columnIndex, PredicateOperator.Like),
                    TokenKind.NotLike => FinishValue(columnIndex, PredicateOperator.NotLike),
                    TokenKind.Symbol => FinishValue(columnIndex, MapSymbol(opToken.Text)),
                    _ => null,
                };

                if (opToken.Kind is TokenKind.IsNull or TokenKind.IsNotNull)
                {
                    _position++;
                }

                // 列名之后接的是普通词、没有结构化运算符：整条按旧整行子串路径处理。
                if (opToken.Kind == TokenKind.Word)
                {
                    return PredicateExpression.NonPredicate;
                }

                if (condition is null)
                {
                    return Invalid();
                }

                clauses.Add(new PredicateClause(isAnd, condition));

                if (_position < _tokens.Count)
                {
                    var connector = _tokens[_position];
                    if (connector.Kind is TokenKind.And or TokenKind.Or)
                    {
                        isAnd = connector.Kind == TokenKind.And;
                        _position++;
                    }
                    else
                    {
                        return Invalid();
                    }
                }
            }

            return new PredicateExpression(true, true, clauses);
        }

        private static PredicateExpression Invalid() =>
            new(true, false, Array.Empty<PredicateClause>());

        private PredicateCondition? FinishValue(int columnIndex, PredicateOperator op)
        {
            _position++;
            if (_position >= _tokens.Count || _tokens[_position].Kind != TokenKind.Word)
            {
                return null;
            }

            var literal = _tokens[_position].Text;
            _position++;
            return new PredicateCondition(columnIndex, op, literal);
        }

        private int ResolveColumn(string name)
        {
            for (var i = 0; i < _columns.Count; i++)
            {
                if (string.Equals(_columns[i].Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
        }

        private static PredicateOperator MapSymbol(string symbol) => symbol switch
        {
            "=" => PredicateOperator.Equal,
            "!=" => PredicateOperator.NotEqual,
            "<>" => PredicateOperator.NotEqual,
            ">" => PredicateOperator.Greater,
            ">=" => PredicateOperator.GreaterOrEqual,
            "<" => PredicateOperator.Less,
            "<=" => PredicateOperator.LessOrEqual,
            _ => PredicateOperator.Equal,
        };
    }
}
