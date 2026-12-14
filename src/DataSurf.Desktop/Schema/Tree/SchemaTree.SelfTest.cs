namespace DataSurf.Desktop.Schema.Tree;

/// <summary>
/// 仅供自检与无人值守校验的 internal 入口；正式运行路径不直接调用。
/// </summary>
internal sealed partial class SchemaTree
{
    /// <summary>自检用：找到第一个挂对象身份的节点。</summary>
    internal SchemaNode? FindFirstObjectNode()
    {
        foreach (var root in _roots)
        {
            if (Find(root) is { } found)
            {
                return found;
            }
        }

        return null;

        static SchemaNode? Find(SchemaNode node)
        {
            if (node.ObjectRef is not null)
            {
                return node;
            }

            foreach (var child in node.Children)
            {
                if (Find(child) is { } found)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
