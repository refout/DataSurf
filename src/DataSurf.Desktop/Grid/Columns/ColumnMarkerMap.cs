namespace DataSurf.Desktop.Grid.Columns;

/// <summary>
/// 列级语言与编码标记。键为结果列下标，空串表示未标记；只做存取与清空，不接语法高亮。
/// 纯字典封装，方便在无界面测试里直接构造断言。
/// </summary>
internal sealed class ColumnMarkerMap
{
    private readonly Dictionary<int, string> _languages = new();
    private readonly Dictionary<int, string> _encodings = new();

    /// <summary>可标记的语言取值：json / sql / xml / text。</summary>
    public static IReadOnlyList<string> LanguageValues { get; } = ["json", "sql", "xml", "text"];

    /// <summary>可标记的编码取值：utf-8 / utf-16。</summary>
    public static IReadOnlyList<string> EncodingValues { get; } = ["utf-8", "utf-16"];

    public string GetLanguage(int index) => _languages.TryGetValue(index, out var value) ? value : string.Empty;

    /// <summary>写入语言标记；传入空串或 null 即清空该列语言。</summary>
    public void SetLanguage(int index, string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            _languages.Remove(index);
            return;
        }

        _languages[index] = language.Trim().ToLowerInvariant();
    }

    public string GetEncoding(int index) => _encodings.TryGetValue(index, out var value) ? value : string.Empty;

    /// <summary>写入编码标记；传入空串或 null 即清空该列编码。</summary>
    public void SetEncoding(int index, string? encoding)
    {
        if (string.IsNullOrWhiteSpace(encoding))
        {
            _encodings.Remove(index);
            return;
        }

        _encodings[index] = encoding.Trim().ToLowerInvariant();
    }

    /// <summary>新结果装载后整体清空标记。</summary>
    public void Clear()
    {
        _languages.Clear();
        _encodings.Clear();
    }
}
