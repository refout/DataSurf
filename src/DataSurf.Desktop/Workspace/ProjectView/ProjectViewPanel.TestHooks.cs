using Avalonia.Controls;

namespace DataSurf.Desktop.Workspace.ProjectView;

internal sealed partial class ProjectViewPanel : Border
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal int RootCountForTest => _viewModel.Roots.Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int NodeCountForTest => _viewModel.Roots.Sum(static root => Walk(root).Count());

    // 仅供测试/自检使用：产品代码不得调用。
    internal int VisibleObjectCountForTest => _viewModel.VisibleObjectCount();

    // 仅供测试/自检使用：产品代码不得调用。
    internal string? SelectedObjectNameForTest => SelectedNode()?.Name;

    // 仅供测试/自检使用：产品代码不得调用。
    internal ProjectNode? SelectedNodeForTest => SelectedNode();

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool FilterFocusedForTest => _filter.IsFocused;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int ApplyFilterForTest(string text)
    {
        _filter.Text = text;
        return _viewModel.ApplyFilter(text);
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool LocateForTest(string name) => LocateByName(name);

    // 仅供测试/自检使用：产品代码不得调用。
    internal Task RefreshForTestAsync() => RefreshAsync();

    // 仅供测试/自检使用：产品代码不得调用。
    internal Task EditSelectedSourceForTestAsync() => EditSelectedSourceAsync();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateSelectedForTest() => ActivateSelected();

    // 仅供测试/自检使用：产品代码不得调用。
    internal ProjectNode? FirstNodeForTest(Func<ProjectNode, bool> predicate) =>
        _viewModel.Roots.SelectMany(Walk).FirstOrDefault(predicate);

    /// <summary>自检：当前是否所有节点都处于收起状态。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool AllCollapsedForTest => !AnyExpanded(_view.Items);

    /// <summary>自检：容器节点是否全部展开。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool ContainersExpandedForTest => AllContainersExpanded(_view.Items);

}
