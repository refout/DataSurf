namespace DataSurf.Core.Schema.Model;

/// <summary>
/// 配色规则：按对象类型与名称模式给一类对象上色。规则按顺序匹配，先命中者生效；
/// 类型留空或填 * 表示不限类型，名称模式留空或填 * 表示不限名称。
/// </summary>
public sealed record ColorRule(string Kind, string Pattern, string Color)
{
    /// <summary>判断规则是否覆盖给定类型与名称的对象。</summary>
    public bool Matches(string? kind, string? name)
    {
        if (!string.IsNullOrWhiteSpace(Kind)
            && !Kind.Equals("*", StringComparison.OrdinalIgnoreCase)
            && !Kind.Equals(kind, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var target = name ?? string.Empty;
        if (string.IsNullOrWhiteSpace(Pattern) || Pattern == "*")
        {
            return true;
        }

        return WildcardMatch(target, Pattern);
    }

    private static bool WildcardMatch(string text, string pattern)
    {
        var segments = pattern.Split('*');
        if (segments.Length == 1)
        {
            return text.Equals(pattern, StringComparison.OrdinalIgnoreCase);
        }

        var segmentIndex = 0;
        var textIndex = 0;
        var leading = segments[0];
        if (leading.Length > 0 && !text.StartsWith(leading, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        segmentIndex = 1;
        textIndex = leading.Length;
        while (segmentIndex < segments.Length - 1)
        {
            var segment = segments[segmentIndex];
            if (segment.Length == 0)
            {
                segmentIndex++;
                continue;
            }

            var found = text.IndexOf(segment, textIndex, StringComparison.OrdinalIgnoreCase);
            if (found < 0)
            {
                return false;
            }

            textIndex = found + segment.Length;
            segmentIndex++;
        }

        var trailing = segments[^1];
        return trailing.Length == 0
            || text.EndsWith(trailing, StringComparison.OrdinalIgnoreCase);
    }
}
