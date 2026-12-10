using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>
/// Schemas 分页自检钩子：供无头测试遍历树节点、读取勾选/展开状态并定位行内箭头与勾选框。
/// </summary>
internal sealed partial class ConnectDialog
{
    /// <summary>树节点只读视图，供测试断言。</summary>
    internal sealed record SchemaNodeView(
        string Key,
        string Label,
        bool IsLeaf,
        bool IsDefaultDatabase,
        bool? CheckState,
        bool IsExpanded,
        int ChildCount);

    /// <summary>自检用：架构分页宿主。</summary>
    internal Control SchemasPageForTest => _pages[3];

    /// <summary>自检用：当前隐藏架构集合（未勾选的叶子）。</summary>
    internal IReadOnlyList<string>? HiddenSchemasForTest => SelectedHiddenSchemas;

    /// <summary>自检用：架构模式输入框。</summary>
    internal TextBox SchemasPatternFieldForTest => _schemasPattern;

    /// <summary>自检用：对象筛选器输入框。</summary>
    internal TextBox ObjectFilterFieldForTest => _objectFilter;

    /// <summary>自检用：重新拉取当前库的架构列表并重建树（对标工具条刷新动作）。</summary>
    internal void RefreshSchemasForTest() => _ = RefreshSchemasAsync();

    /// <summary>自检用：树过滤搜索框。</summary>
    internal TextBox? SchemaSearchForTest => _schemaSearch;

    /// <summary>自检用：按 key 取节点视图。</summary>
    internal SchemaNodeView? SchemaNodeForTest(string key) => FindNode(key) is { } node ? ToView(node) : null;

    /// <summary>自检用：遍历全部节点（含折叠节点）的视图。</summary>
    internal IReadOnlyList<SchemaNodeView> SchemaNodesForTest() =>
        _schemaTreeRoot is null
            ? Array.Empty<SchemaNodeView>()
            : WalkNodes(_schemaTreeRoot).Select(ToView).ToArray();

    /// <summary>自检用：按 key 取行内展开箭头。</summary>
    internal ToggleButton? SchemaArrowControlForTest(string key) => FindRow(key)?.Arrow;

    /// <summary>自检用：按 key 取行内勾选框。</summary>
    internal CheckBox? SchemaCheckControlForTest(string key) => FindRow(key)?.Check;

    /// <summary>自检用：当前渲染可见的节点 key（含过滤后保留的父链）。</summary>
    internal IReadOnlyList<string> VisibleSchemaKeysForTest() => _schemaRows.Keys.ToArray();

    /// <summary>自检用：写入树过滤文本并触发重渲染。</summary>
    internal void SetSchemaFilterForTest(string text)
    {
        if (_schemaSearch is not null)
        {
            _schemaSearch.Text = text;
        }
    }

    /// <summary>自检用：展开指定数据库节点（替代旧版下拉选库）。</summary>
    internal void ExpandDatabaseForTest(string name)
    {
        var node = FindNode("db:" + name);
        if (node is null)
        {
            return;
        }

        node.IsExpanded = true;
        RenderSchemaTree();
    }

    /// <summary>自检用：按 key 直接写入勾选状态（含批量节点联动），不依赖行控件是否已渲染。</summary>
    internal void SetSchemaCheckForTest(string key, bool? value)
    {
        var node = FindNode(key);
        if (node is null)
        {
            return;
        }

        if (node.IsLeaf)
        {
            node.CheckState = value == true;
            RecomputeAncestors(node.Parent);
        }
        else
        {
            var v = value == true;
            foreach (var leaf in DescendantLeaves(node))
            {
                leaf.CheckState = v;
            }

            node.CheckState = v;
            RecomputeAncestors(node.Parent);
        }

        SyncRowChecks();
    }

    private SchemaNode? FindNode(string key) =>
        _schemaTreeRoot is null ? null : FindNode(_schemaTreeRoot, key);

    private static SchemaNode? FindNode(SchemaNode node, string key)
    {
        if (node.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
        {
            return node;
        }

        foreach (var child in node.Children)
        {
            var hit = FindNode(child, key);
            if (hit is not null)
            {
                return hit;
            }
        }

        return null;
    }

    private SchemaRow? FindRow(string key) =>
        _schemaRows.TryGetValue(key, out var row) ? row : null;

    private static IEnumerable<SchemaNode> WalkNodes(SchemaNode node)
    {
        yield return node;
        foreach (var child in node.Children)
        {
            foreach (var descendant in WalkNodes(child))
            {
                yield return descendant;
            }
        }
    }

    private static SchemaNodeView ToView(SchemaNode node) =>
        new(
            node.Key,
            node.Label,
            node.IsLeaf,
            node.IsDefaultDatabase,
            node.CheckState,
            node.IsExpanded,
            node.Children.Count);

    /// <summary>自检用：当前驱动是否提供按架构勾选。</summary>
    internal bool SupportsSchemaSelectionForTest => SupportsSchemaSelection;

    /// <summary>自检用：不支持架构勾选时的只读提示块。</summary>
    internal TextBlock? SchemaUnavailableHintForTest => _schemaUnavailableHint;

    /// <summary>自检用：架构工具条是否可见。</summary>
    internal bool SchemaToolbarVisibleForTest => _schemaToolbar?.IsVisible == true;

    /// <summary>自检用：架构树宿主是否可见。</summary>
    internal bool SchemaTreeHostVisibleForTest => _schemaTreeHost?.IsVisible == true;

    /// <summary>自检用：架构模式行是否可用。</summary>
    internal bool SchemaPatternRowEnabledForTest => _patternRow?.IsEnabled != false;

    /// <summary>自检用：对象筛选器行是否可用。</summary>
    internal bool SchemaFilterRowEnabledForTest => _filterRow?.IsEnabled != false;
}
