namespace DataSurf.Desktop.Workspace.History;
/// <summary>对象导航的一个落点：结构树或结果页能定位到的表或视图。</summary>
internal sealed record ObjectTarget(string Schema, string Name)
{
    public string Qualified => string.IsNullOrEmpty(Schema) ? Name : Schema + "." + Name;
}

/// <summary>
/// 对象导航后退 / 前进栈：打开新对象时压栈，后退不丢前进分支；
/// 从历史里走到一半又打开新对象时，裁掉被越过的前进记录。
/// 与编辑器光标级历史相互独立，只记库对象。
/// </summary>
internal sealed class NavigationHistory
{
    private const int MaxEntries = 100;

    private readonly List<ObjectTarget> _entries = new();
    private int _index = -1;

    public bool CanGoBack => _index > 0;

    public bool CanGoForward => _index >= 0 && _index < _entries.Count - 1;

    public ObjectTarget? Current =>
        _index >= 0 && _index < _entries.Count ? _entries[_index] : null;

    /// <summary>记录一次对象跳转；停在同一对象上不重复入栈。</summary>
    public void Record(ObjectTarget target)
    {
        if (Current is { } current
            && current.Schema.Equals(target.Schema, StringComparison.OrdinalIgnoreCase)
            && current.Name.Equals(target.Name, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (_index >= 0 && _index < _entries.Count - 1)
        {
            _entries.RemoveRange(_index + 1, _entries.Count - _index - 1);
        }

        _entries.Add(target);
        if (_entries.Count > MaxEntries)
        {
            _entries.RemoveAt(0);
        }

        _index = _entries.Count - 1;
    }

    /// <summary>后退到上一个对象；没有更早落点时返回 <see langword="false"/>。</summary>
    /// <param name="target">后退后的落点对象。</param>
    /// <returns>能后退返回 <see langword="true"/>，否则返回 <see langword="false"/>。</returns>
    public bool GoBack(out ObjectTarget? target)
    {
        target = null;
        if (!CanGoBack)
        {
            return false;
        }

        _index--;
        target = _entries[_index];
        return true;
    }

    /// <summary>前进到下一个对象；没有更前落点时返回 <see langword="false"/>。</summary>
    /// <param name="target">前进后的落点对象。</param>
    /// <returns>能前进返回 <see langword="true"/>，否则返回 <see langword="false"/>。</returns>
    public bool GoForward(out ObjectTarget? target)
    {
        target = null;
        if (!CanGoForward)
        {
            return false;
        }

        _index++;
        target = _entries[_index];
        return true;
    }

    internal int CountForTest => _entries.Count;

    internal int IndexForTest => _index;
}
