using Avalonia.Controls;

namespace DataSurf.Desktop.Schema.Ddl;

internal sealed partial class DdlPreviewWindow : Window
{
    /// <summary>自检用：当前窗口展示的 DDL 正文。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string CurrentDdlForTest => _currentText;

}
