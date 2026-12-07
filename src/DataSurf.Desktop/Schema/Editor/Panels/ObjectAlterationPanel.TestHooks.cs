using Avalonia.Controls;

namespace DataSurf.Desktop.Schema.Editor.Panels;

internal sealed partial class ObjectAlterationPanel : Window
{
    /// <summary>自检用：当前预览区的 DDL 正文。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string PreviewDdlForTest => _preview.Text ?? string.Empty;

    /// <summary>自检用：最近一次执行状态明细。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string StatusForTest => _status.Text ?? string.Empty;

}
