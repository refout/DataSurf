namespace DataSurf.Core.History;

/// <summary>
/// 控制台历史翻页。0 表示当前草稿，1 表示最新一条历史；翻到草稿时恢复原文。
/// 只做游标和草稿，不碰编辑器，便于单测。
/// </summary>
public sealed class QueryHistoryBrowser
{
    private readonly IReadOnlyList<string> _items;
    private int _cursor;
    private string _draft = string.Empty;

    public QueryHistoryBrowser(IEnumerable<string> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        _items = items.ToArray();
    }

    public int Count => _items.Count;

    /// <summary>0 为草稿，1..Count 为历史条目，1 最新。</summary>
    public int Position => _cursor;

    public bool AtDraft => _cursor == 0;

    public string Current => _cursor == 0 ? _draft : _items[_cursor - 1];

    /// <summary>往更早翻；第一次翻时把当前编辑内容存为草稿。到最早一条返回 false。</summary>
    public bool Previous(string currentText)
    {
        if (_cursor == 0)
        {
            _draft = currentText ?? string.Empty;
        }

        if (_cursor >= _items.Count)
        {
            return false;
        }

        _cursor++;
        return true;
    }

    /// <summary>往更新翻；回到 0 时 <see cref="Current"/> 是草稿。已经在草稿返回 false。</summary>
    public bool Next()
    {
        if (_cursor == 0)
        {
            return false;
        }

        _cursor--;
        return true;
    }

    public void Reset()
    {
        _cursor = 0;
        _draft = string.Empty;
    }
}
