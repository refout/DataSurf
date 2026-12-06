using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema.Tree;
/// <summary>
/// 仅供自检与无人值守校验的 internal 入口；正式运行路径不直接调用。
/// </summary>
internal sealed partial class SchemaTree
{

    /// <summary>显示全部模式用的入口；隐藏集合为空时等价于刷新。</summary>
    internal void ClearHiddenForTest() => _hiddenChanged?.Invoke(Array.Empty<string>());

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

    /// <summary>自检用：按名字找根层的已保存连接节点。</summary>
    internal TreeViewItem? SavedNodeForTest(string name) =>
        _view.Items.OfType<TreeViewItem>().FirstOrDefault(
            node => node.Tag is SavedConnection saved
                    && saved.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>自检用：走一遍菜单同款装配与派发逻辑，回读送出的 DDL 正文。</summary>
    internal async Task OpenDdlInConsoleForTestAsync(ObjectRef reference, IDbSession session) =>
        await OpenDdlInConsoleAsync(reference, session);

    /// <summary>自检用：列出对象右键菜单的全部文案，核对动作确实挂出。</summary>
    internal IReadOnlyList<string> ObjectMenuHeadersForTest(ObjectRef reference, IDbSession session)
    {
        var menu = BuildObjectMenu(reference, session);
        var headers = new List<string>();
        CollectHeaders(menu.Items);
        return headers;

        void CollectHeaders(System.Collections.IEnumerable menuItems)
        {
            foreach (var entry in menuItems)
            {
                if (entry is MenuItem item)
                {
                    headers.Add(item.Header?.ToString() ?? string.Empty);
                    CollectHeaders(item.Items);
                }
            }
        }
    }

    /// <summary>自检用：列出模式右键菜单的全部文案。</summary>
    internal IReadOnlyList<string> ContainerMenuHeadersForTest(ContainerInfo container, IDbSession session)
    {
        var menu = BuildContainerMenu(container, session);
        var headers = new List<string>();
        CollectHeaders(menu.Items);
        return headers;

        void CollectHeaders(System.Collections.IEnumerable menuItems)
        {
            foreach (var entry in menuItems)
            {
                if (entry is MenuItem item)
                {
                    headers.Add(item.Header?.ToString() ?? string.Empty);
                    CollectHeaders(item.Items);
                }
            }
        }
    }

    /// <summary>自检用：列出数据库节点右键菜单的全部文案，核对“修改授权”入口挂出。</summary>
    internal IReadOnlyList<string> DatabaseMenuHeadersForTest(string database)
    {
        var menu = BuildDatabaseMenu(database);
        var headers = new List<string>();
        CollectHeaders(menu.Items);
        return headers;

        void CollectHeaders(System.Collections.IEnumerable menuItems)
        {
            foreach (var entry in menuItems)
            {
                if (entry is MenuItem item)
                {
                    headers.Add(item.Header?.ToString() ?? string.Empty);
                    CollectHeaders(item.Items);
                }
            }
        }
    }

    /// <summary>自检用：列出已保存连接右键菜单的全部文案。</summary>
    internal IReadOnlyList<string> SavedMenuHeadersForTest(SavedConnection saved)
    {
        var menu = BuildSavedMenu(saved);
        var headers = new List<string>();
        CollectHeaders(menu.Items);
        return headers;

        void CollectHeaders(System.Collections.IEnumerable menuItems)
        {
            foreach (var entry in menuItems)
            {
                if (entry is MenuItem item)
                {
                    headers.Add(item.Header?.ToString() ?? string.Empty);
                    CollectHeaders(item.Items);
                }
            }
        }
    }
}
