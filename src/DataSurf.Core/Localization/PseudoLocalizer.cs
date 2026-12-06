namespace DataSurf.Core.Localization;

/// <summary>
/// 伪本地化（qps-ploc）：给元音加重音、外层方括号包裹，并按约 30% 拉长，
/// 用来在自检里暴露固定宽度与文案截断问题；不参与正式发布。
/// </summary>
internal static class PseudoLocalizer
{
    private static readonly Dictionary<char, char> Accents = new()
    {
        ['a'] = 'ä',
        ['e'] = 'ë',
        ['i'] = 'ï',
        ['o'] = 'ö',
        ['u'] = 'ü',
        ['A'] = 'Ä',
        ['E'] = 'Ë',
        ['I'] = 'Ï',
        ['O'] = 'Ö',
        ['U'] = 'Ü',
    };

    private const string Filler = "ŵxyzż";

    public static string Transform(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        var builder = new System.Text.StringBuilder(value.Length * 2);
        foreach (var ch in value)
        {
            builder.Append(Accents.TryGetValue(ch, out var accented) ? accented : ch);
        }

        var transformed = builder.ToString();
        var targetLength = (int)Math.Ceiling(transformed.Length * 1.3);
        var fillIndex = 0;
        while (transformed.Length < targetLength)
        {
            transformed += Filler[fillIndex++ % Filler.Length];
        }

        return "[[" + transformed + "]]";
    }
}
