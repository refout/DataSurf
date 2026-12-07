using Avalonia.Controls;

namespace DataSurf.Desktop.Schema.Tree;

internal sealed partial class TreeGroupingPanel : Window
{
    /// <summary>自检用：分组模型本体。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal TreeGroupingModel ModelForTest => _model;

    /// <summary>自检用：当前选中节点。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal GroupNode? SelectedForTest => _selected;

    /// <summary>自检用：把指定节点设为选中并回写模型选择。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SelectForTest(GroupNode node) => _selected = node;

}
