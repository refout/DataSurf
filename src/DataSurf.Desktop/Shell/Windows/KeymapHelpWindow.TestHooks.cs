using Avalonia.Controls;

namespace DataSurf.Desktop.Shell.Windows;

internal sealed partial class KeymapHelpWindow : Window
{
    /// <summary>目录解析出的全部条目（未过滤），供对齐测试与自检计数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    public IReadOnlyList<KeymapHelpEntry> EntriesForTest { get; }

    /// <summary>当前过滤后可见的条目数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    public int VisibleCountForTest => _body.Children.Count;

    /// <summary>存在条目的分组数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    public int GroupCountForTest { get; }

}
