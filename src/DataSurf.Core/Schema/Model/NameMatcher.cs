namespace DataSurf.Core.Schema.Model;

/// <summary>
/// 结构树名称过滤匹配：大小写不敏感，支持 <c>*</c> 通配；空模式视为全命中。
/// 纯文本分段匹配，不走正则，避免 AOT 裁剪下的正则回退问题。
/// </summary>
public static class NameMatcher
{
    /// <summary>判断 <paramref name="name"/> 是否命中过滤模式。</summary>
    /// <param name="name">节点显示名。</param>
    /// <param name="pattern">过滤框文本；空或空白表示不过滤。</param>
    public static bool Matches(string name, string? pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return true;
        }

        var token = pattern.Trim();
        if (token.Length == 0)
        {
            return true;
        }

        if (token.IndexOf('*') < 0)
        {
            return name.Contains(token, StringComparison.OrdinalIgnoreCase);
        }

        var segments = token.Split('*');
        var cursor = 0;
        var lower = name.ToLowerInvariant();
        var first = true;
        foreach (var raw in segments)
        {
            var segment = raw.ToLowerInvariant();
            if (segment.Length == 0)
            {
                first = false;
                continue;
            }

            var index = lower.IndexOf(segment, cursor, StringComparison.Ordinal);
            if (index < 0)
            {
                return false;
            }

            // 首段没有前置通配时必须从名字开头命中；末段没有尾通配时必须落到名字末尾。
            if (first && !token.StartsWith('*') && index != 0)
            {
                return false;
            }

            cursor = index + segment.Length;
            first = false;
        }

        if (!token.EndsWith('*') && cursor != lower.Length)
        {
            return false;
        }

        return true;
    }
}
