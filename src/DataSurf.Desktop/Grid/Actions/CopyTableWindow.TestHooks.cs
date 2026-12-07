using Avalonia.Controls;

namespace DataSurf.Desktop.Grid.Actions;

internal sealed partial class CopyTableWindow : Window
{
    /// <summary>自检/截图用：切换「清空后写入」口径并刷新按钮文案与配色。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetTruncateForTest(bool truncate)
    {
        _truncateExisting.IsChecked = truncate;
        _keepExisting.IsChecked = !truncate;
    }

}
