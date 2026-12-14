using Avalonia.Controls;
using Avalonia.Threading;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema.Tree;
/// <summary>
/// 展开、收起与重读元数据：定位展开、全展/全收、子节点缓存丢弃与对象列刷新。
/// </summary>
internal sealed partial class SchemaTree
{

    /// <summary>全部折叠到连接层，对应 DataGrip 工具栏的折叠按钮。</summary>
    public void CollapseAll()
    {
        foreach (var item in _view.Items.OfType<TreeViewItem>())
        {
            item.IsExpanded = false;
        }
    }

    private static IEnumerable<ObjectRef> Walk(TreeViewItem node)
    {
        if (node.Tag is ObjectRef reference)
        {
            yield return reference;
        }

        foreach (var child in node.Items)
        {
            if (child is not TreeViewItem nested)
            {
                continue;
            }

            foreach (var found in Walk(nested))
            {
                yield return found;
            }
        }
    }

    /// <summary>展开到某个对象并选中它；智能体要求聚焦时走这里。</summary>
    internal async Task<bool> RevealAsync(string schema, string table)
    {
        TreeViewItem? containerNode = null;
        foreach (var root in _view.Items)
        {
            if (root is TreeViewItem parent)
            {
                containerNode = FindContainer(parent, 0);
                if (containerNode is not null)
                {
                    break;
                }
            }
        }

        TreeViewItem? FindContainer(TreeViewItem node, int depth)
        {
            if (depth > 3)
            {
                return null;
            }

            foreach (var child in node.Items)
            {
                if (child is not TreeViewItem candidate)
                {
                    continue;
                }

                if (Labels.TryGetValue(candidate, out var label)
                    && label.Equals(schema, StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }

                if (FindContainer(candidate, depth + 1) is { } nested)
                {
                    return nested;
                }
            }

            return null;
        }

        if (containerNode is null)
        {
            return false;
        }

        containerNode.IsExpanded = true;
        for (var attempt = 0; attempt < 25; attempt++)
        {
            if (Find(containerNode, table, new List<TreeViewItem>()) is { } path)
            {
                foreach (var ancestor in path)
                {
                    ancestor.IsExpanded = true;
                }

                path[^1].IsSelected = true;
                path[^1].BringIntoView();
                return true;
            }

            await Task.Delay(120);
        }

        return false;

        // 把命中节点的祖先链一起带出来，逐层展开才看得见；分组节点先展开，等对象节点挂上来再找。
        static List<TreeViewItem>? Find(TreeViewItem node, string name, List<TreeViewItem> trail)
        {
            foreach (var child in node.Items)
            {
                if (child is not TreeViewItem candidate)
                {
                    continue;
                }

                if (candidate.Tag is ObjectRef reference
                    && reference.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    return new List<TreeViewItem>(trail) { candidate };
                }

                if (candidate.Tag is SchemaGroupRef)
                {
                    candidate.IsExpanded = true;
                }

                trail.Add(candidate);
                if (Find(candidate, name, trail) is { } nested)
                {
                    return nested;
                }

                trail.RemoveAt(trail.Count - 1);
            }

            return null;
        }
    }

    /// <summary>全展开会触发各层的按需加载，收起只改可见状态，不丢已加载的节点。</summary>
    public void SetExpanded(bool expand)
    {
        foreach (var item in _view.Items)
        {
            if (item is TreeViewItem node)
            {
                Walk(node);
            }
        }

        // 按需层是异步挂上来的：同步遍历看不到后补的分组与对象节点；展开时稍后再扫一遍，
        // 把新出现的层逐级展开，重复到没有新节点可展开为止，保证"全部展开"真的展开到对象层。
        if (expand)
        {
            Dispatcher.UIThread.Post(ExpandAsyncLayers, DispatcherPriority.Loaded);
        }

        void Walk(TreeViewItem node)
        {
            node.IsExpanded = expand;
            foreach (var child in node.Items)
            {
                if (child is TreeViewItem nested)
                {
                    Walk(nested);
                }
            }
        }
    }

    /// <summary>异步补齐按需层的展开：分组/对象节点随 Expanded 回调挂上，逐轮扫到新节点就展开。</summary>
    private async void ExpandAsyncLayers()
    {
        for (var pass = 0; pass < 10; pass++)
        {
            var expandedAny = false;
            foreach (var root in _view.Items.OfType<TreeViewItem>())
            {
                expandedAny |= ExpandPass(root);
            }

            if (!expandedAny)
            {
                return;
            }

            await Task.Delay(120);
        }

        bool ExpandPass(TreeViewItem node)
        {
            var changed = false;
            foreach (var child in node.Items.OfType<TreeViewItem>())
            {
                if (!child.IsExpanded)
                {
                    child.IsExpanded = true;
                    changed = true;
                }

                changed |= ExpandPass(child);
            }

            return changed;
        }
    }

    /// <summary>丢掉树里已加载的子节点与本地筛选，再从服务器重读元数据；对应强制刷新。</summary>
    public async Task ForceRefreshAsync()
    {
        DiscardChildrenCache(_view.Items);
        InvalidateObjectCache();
        ApplyFilter(string.Empty);
        if (_reload is not null)
        {
            await _reload();
        }
    }

    /// <summary>清空容器对象清单缓存；结构改写、强制重读或断开连接时调用，避免树里留下旧对象。</summary>
    internal void InvalidateObjectCache() => _containerObjectCache.Clear();

    /// <summary>重读选中对象的列元数据；返回列数，对象级刷新与无人值守自检共用。</summary>
    internal async Task<int> RefreshObjectFragmentAsync(ObjectRef reference, IDbSession session)
    {
        var columns = await session.GetColumnsAsync(reference.Container, reference.Name, CancellationToken.None);
        _report("已刷新 " + reference.Name + "：" + columns.Count + " 列");
        return columns.Count;
    }

    private static void DiscardChildrenCache(IEnumerable<object?> items)
    {
        foreach (var entry in items)
        {
            if (entry is not TreeViewItem node)
            {
                continue;
            }

            if (node.Tag is ObjectRef)
            {
                node.Items.Clear();
                continue;
            }

            DiscardChildrenCache(node.Items);
        }
    }

    /// <summary>展开目标对象节点并把“列”分组一并展开；子节点按需异步加载，最多等 3 秒。</summary>
    internal async Task<bool> ExpandColumnsAsync(ObjectRef reference)
    {
        var node = FindNode(_view.Items, reference);
        if (node is null)
        {
            return false;
        }

        node.IsExpanded = true;
        for (var attempt = 0; attempt < 25; attempt++)
        {
            await Task.Delay(120);
            var loading = node.Items.OfType<TreeViewItem>()
                .Any(child => Labels.TryGetValue(child, out var label) && label == "载入中…");
            if (node.Items.Count > 0 && !loading)
            {
                break;
            }
        }

        foreach (var child in node.Items)
        {
            if (child is TreeViewItem group
                && Labels.TryGetValue(group, out var label)
                && label == "列")
            {
                group.IsExpanded = true;
            }
        }

        return true;
    }

    private TreeViewItem? FindNode(IEnumerable<object?> items, ObjectRef reference)
    {
        foreach (var entry in items)
        {
            if (entry is not TreeViewItem node)
            {
                continue;
            }

            if (node.Tag is ObjectRef found
                && found.Container == reference.Container
                && found.Name == reference.Name
                && found.Kind == reference.Kind)
            {
                return node;
            }

            var nested = FindNode(node.Items, reference);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }
}
