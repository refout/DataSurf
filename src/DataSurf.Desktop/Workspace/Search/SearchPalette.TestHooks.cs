using Avalonia.Controls;

namespace DataSurf.Desktop.Workspace.Search;

internal sealed partial class SearchPalette : Border
{
    /// <summary>自检用：写入查询词并返回当前候选条数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int SetQueryForTest(string text)
    {
        _query.Text = text;
        Refresh();
        return _shown.Count;
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateForTest() => ActivateCurrent();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void MoveToGroupForTest(bool forward) => MoveToGroup(forward);

    // 仅供测试/自检使用：产品代码不得调用。
    internal void CycleTabForTest(bool forward) => CycleTab(forward);

    // 仅供测试/自检使用：产品代码不得调用。
    internal string? ActiveKindFilterForTest => _kindFilter;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int SelectedIndexForTest => _list.SelectedIndex;

    // 仅供测试/自检使用：产品代码不得调用。
    internal SearchScope ScopeForTest => Scope;

    // 仅供测试/自检使用：产品代码不得调用。
    internal SearchTextContext TextContextForTest => TextContext;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int FilteredCountForTest => _shown.Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal string? ScopeHintForTest => _scopeHint;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void RefreshForTest() => Refresh();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetScopeForTest(SearchScope scope) => _scopeBox.SelectedIndex = (int)scope;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetTextContextForTest(SearchTextContext context) => _contextBox.SelectedIndex = (int)context;

}
