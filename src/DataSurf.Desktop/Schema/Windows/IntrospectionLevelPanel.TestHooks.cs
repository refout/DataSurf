using Avalonia.Controls;
using DataSurf.Core;

namespace DataSurf.Desktop.Schema.Windows;

internal sealed partial class IntrospectionLevelPanel : Window
{
    /// <summary>自检用：当前选中级别。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IntrospectionLevel LevelForTest => _current;

}
