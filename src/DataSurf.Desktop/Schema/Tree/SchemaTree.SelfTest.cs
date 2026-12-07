using Avalonia.Controls;

namespace DataSurf.Desktop.Schema.Tree;
/// <summary>
/// 仅供自检与无人值守校验的 internal 入口；正式运行路径不直接调用。
/// </summary>
internal sealed partial class SchemaTree
{


    /// <summary>自检用：找到第一个挂对象身份的节点。</summary>
    internal TreeViewItem? FindFirstObjectNode()
    {
        foreach (var item in _view.Items)
        {
            if (item is TreeViewItem node && Find(node) is { } found)
            {
                return found;
            }
        }

        return null;

        static TreeViewItem? Find(TreeViewItem node)
        {
            if (node.Tag is ObjectRef)
            {
                return node;
            }

            foreach (var child in node.Items)
            {
                if (child is TreeViewItem nested && Find(nested) is { } found)
                {
                    return found;
                }
            }

            return null;
        }
    }






}
