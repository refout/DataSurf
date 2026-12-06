using DataSurf.Abstractions;

namespace DataSurf.Core.Connections;

/// <summary>
/// 数据源剪切/粘贴的内存剪贴板。剪切后原条目已从存储移除，粘贴时复制一份新 id、重名加后缀；
/// 复制粘贴保留原条目。进程内有效，不落盘，与系统剪贴板互不干扰。
/// </summary>
public static class DataSourceClipboard
{
    private static SavedConnection? _item;
    private static bool _isCut;

    /// <summary>剪贴板里是否有待粘贴条目。</summary>
    public static bool HasItem => _item is not null;

    /// <summary>当前条目是否来自剪切（粘贴后清空剪贴板）。</summary>
    public static bool IsCut => _isCut;

    /// <summary>剪切：条目从原位置移除后进入剪贴板。</summary>
    public static void Cut(SavedConnection item)
    {
        _item = item;
        _isCut = true;
    }

    /// <summary>复制：条目保留在原位置，副本进入剪贴板。</summary>
    public static void Copy(SavedConnection item)
    {
        _item = item;
        _isCut = false;
    }

    /// <summary>取出待粘贴条目；剪切件取出后清空剪贴板，复制件可重复粘贴。</summary>
    public static SavedConnection? Take()
    {
        var item = _item;
        if (_isCut)
        {
            _item = null;
            _isCut = false;
        }

        return item;
    }

    /// <summary>清空剪贴板。</summary>
    public static void Clear()
    {
        _item = null;
        _isCut = false;
    }
}
