using Avalonia.Controls;
using Avalonia.Threading;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema.Tree;

/// <summary>
/// 展开、收起与重读元数据：定位展开、全展/全收、子节点缓存丢弃与对象列刷新。
/// 展开折叠只改模型的展开态与可见集合，不增删嵌套控件。
/// </summary>
internal sealed partial class SchemaTree
{
    /// <summary>全部折叠到连接层，对应 DataGrip 工具栏的折叠按钮。</summary>
    public void CollapseAll()
    {
        foreach (var root in _roots)
        {
            SetNodeExpanded(root, false);
        }

        RebuildVisible();
    }

    /// <summary>展开到某个对象并选中它；智能体要求聚焦时走这里。</summary>
    internal async Task<bool> RevealAsync(string schema, string table)
    {
        SchemaNode? containerNode = null;
        foreach (var root in _roots)
        {
            containerNode = FindContainer(root, 0);
            if (containerNode is not null)
            {
                break;
            }
        }

        SchemaNode? FindContainer(SchemaNode node, int depth)
        {
            if (depth > 3)
            {
                return null;
            }

            foreach (var child in node.Children)
            {
                if (child.SchemaRef is { } schemaRef
                    && schemaRef.Name.Equals(schema, StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }

                if (FindContainer(child, depth + 1) is { } nested)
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
        RebuildVisible();

        for (var attempt = 0; attempt < 25; attempt++)
        {
            if (Find(containerNode, table, new List<SchemaNode>()) is { } path)
            {
                foreach (var ancestor in path)
                {
                    ancestor.IsExpanded = true;
                }

                var target = path[^1];
                RebuildVisible();
                _view.SelectedItem = target;
                target.RowContainer?.BringIntoView();
                return true;
            }

            await Task.Delay(120);
        }

        return false;

        // 把命中节点的祖先链一起带出来，逐层展开才看得见；分组节点先展开，等对象节点挂上来再找。
        static List<SchemaNode>? Find(SchemaNode node, string name, List<SchemaNode> trail)
        {
            foreach (var candidate in node.Children)
            {
                if (candidate.ObjectRef is { } reference
                    && reference.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    return new List<SchemaNode>(trail) { candidate };
                }

                if (candidate.GroupRef is not null)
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
        foreach (var root in _roots)
        {
            SetNodeExpanded(root, expand);
        }

        RebuildVisible();

        // 按需层是异步挂上来的：同步遍历看不到后补的分组与对象节点；展开时稍后再扫一遍，
        // 把新出现的层逐级展开，重复到没有新节点可展开为止，保证"全部展开"真的展开到对象层。
        if (expand)
        {
            Dispatcher.UIThread.Post(ExpandAsyncLayers, DispatcherPriority.Loaded);
        }
    }

    private static void SetNodeExpanded(SchemaNode node, bool expand)
    {
        node.IsExpanded = expand;
        foreach (var child in node.Children)
        {
            SetNodeExpanded(child, expand);
        }
    }

    /// <summary>异步补齐按需层的展开：分组/对象节点随加载器挂上，逐轮扫到新节点就展开。</summary>
    private async void ExpandAsyncLayers()
    {
        for (var pass = 0; pass < 10; pass++)
        {
            var loadedAny = false;
            foreach (var root in _roots)
            {
                loadedAny |= await ExpandPass(root);
            }

            RebuildVisible();
            if (!loadedAny)
            {
                return;
            }

            await Task.Delay(120);
        }

        async Task<bool> ExpandPass(SchemaNode node)
        {
            var changed = false;
            if (node.HasChildren && !node.IsLoaded && node.ChildrenLoader is { } loader)
            {
                await SafeRunLoaderAsync(node, loader);
                changed = true;
            }

            node.IsExpanded = true;
            foreach (var child in node.Children)
            {
                changed |= await ExpandPass(child);
            }

            return changed;
        }
    }

    /// <summary>丢掉树里已加载的子节点与本地筛选，再从服务器重读元数据；对应强制刷新。</summary>
    public async Task ForceRefreshAsync()
    {
        DiscardChildrenCache(_roots);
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

    private static void DiscardChildrenCache(IEnumerable<SchemaNode> items)
    {
        foreach (var node in items)
        {
            if (node.ObjectRef is not null)
            {
                node.Children.Clear();
                continue;
            }

            DiscardChildrenCache(node.Children);
        }
    }

    /// <summary>展开目标对象节点并把“列”分组一并展开；子节点按需异步加载，最多等 3 秒。</summary>
    internal async Task<bool> ExpandColumnsAsync(ObjectRef reference)
    {
        var node = FindNode(_roots, reference);
        if (node is null)
        {
            return false;
        }

        node.IsExpanded = true;
        RebuildVisible();
        for (var attempt = 0; attempt < 25; attempt++)
        {
            await Task.Delay(120);
            var loading = node.Children.Any(static child =>
                child.Kind == SchemaNodeKind.Placeholder && child.Label == "载入中…");
            if (node.Children.Count > 0 && !loading)
            {
                break;
            }
        }

        foreach (var child in node.Children)
        {
            if (child.Label == "列")
            {
                child.IsExpanded = true;
            }
        }

        RebuildVisible();
        return true;
    }

    private static SchemaNode? FindNode(IEnumerable<SchemaNode> items, ObjectRef reference)
    {
        foreach (var node in items)
        {
            if (node.ObjectRef is { } found
                && found.Container == reference.Container
                && found.Name == reference.Name
                && found.Kind == reference.Kind)
            {
                return node;
            }

            var nested = FindNode(node.Children, reference);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    /// <summary>行三角点击：未加载先跑加载器，已加载则切展开态；加载异常就地收住并挂重试行。</summary>
    private async Task ToggleNodeAsync(SchemaNode node)
    {
        if (!node.HasChildren)
        {
            return;
        }

        if (!node.IsLoaded && node.ChildrenLoader is { } loader)
        {
            node.IsExpanded = true;
            await SafeRunLoaderAsync(node, loader);
            RebuildVisible();
            return;
        }

        node.IsExpanded = !node.IsExpanded;
        RebuildVisible();
    }

    private async Task SafeRunLoaderAsync(SchemaNode node, Func<Task> loader)
    {
        try
        {
            await loader();
            node.IsLoaded = true;
        }
        catch (Exception ex)
        {
            node.Children.Clear();
            node.Children.Add(FailureNode(node, Describe(ex), () => SafeRunLoaderAsync(node, loader)));
        }
    }
}
