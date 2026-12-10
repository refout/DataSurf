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

    /// <summary>用历史语句序列初始化翻页器；条目按“最新在前”传入。</summary>
    /// <param name="items">可翻页的历史语句。</param>
    /// <exception cref="ArgumentNullException"><paramref name="items"/> 为 <see langword="null"/>。</exception>
    public QueryHistoryBrowser(IEnumerable<string> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        _items = items.ToArray();
    }

    /// <summary>历史条目总数。</summary>
    public int Count => _items.Count;

    /// <summary>0 为草稿，1..Count 为历史条目，1 最新。</summary>
    public int Position => _cursor;

    /// <summary>当前游标是否停在草稿位（0）。</summary>
    public bool AtDraft => _cursor == 0;

    /// <summary>当前应回显的文本：草稿位为暂存草稿，否则为对应历史条目。</summary>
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

    /// <summary>游标回到草稿位并清空暂存草稿。</summary>
    public void Reset()
    {
        _cursor = 0;
        _draft = string.Empty;
    }
}
