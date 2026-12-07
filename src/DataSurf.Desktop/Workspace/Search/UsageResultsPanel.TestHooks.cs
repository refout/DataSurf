using Avalonia.Controls;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Workspace.Search;

internal sealed partial class UsageResultsPanel : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal int ResultsCountForTest => _model.TotalCount;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int GroupCountForTest => _model.GroupCount;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int VisibleCountForTest => _model.VisibleCount;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int FilteredCountForTest => _model.FilteredCount;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int TreeDepthForTest => UsageTreeBuilder.Depth(_model.Tree);

    // 仅供测试/自检使用：产品代码不得调用。
    internal int RecentCountForTest => _model.Recent.Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal UsageGroupingMode CurrentGroupingForTest => _model.Grouping;

    // 仅供测试/自检使用：产品代码不得调用。
    internal UiSettings SettingsForTest => _settings;

    // 仅供测试/自检使用：产品代码不得调用。
    internal string? PreviewForTest => string.IsNullOrWhiteSpace(_previewText) ? null : _previewText;

    // 仅供测试/自检使用：产品代码不得调用。
    internal UsageHit? SelectedHitForTest { get; private set; }

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool IsLoadedForTest => _loaded;

    // 仅供测试/自检使用：产品代码不得调用。
    internal Task RerunForTestAsync() => LoadAsync();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ToggleSortForTest()
    {
        _model.CycleSortMode();
        RefreshList();
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetFilterForTest(UsageFilterKind kind, bool value)
    {
        _model.SetFilter(kind, value);
        Persist();
        RefreshList();
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetGroupingForTest(UsageGroupingMode mode)
    {
        _model.SetGrouping(mode);
        Persist();
        RefreshList();
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ExcludeSelectedForTest()
    {
        _operatedNode = SelectedNode();
        _model.ExcludeNode(_operatedNode);
        RefreshList();
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal void IncludeSelectedForTest()
    {
        _model.IncludeNode(_operatedNode);
        RefreshList();
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal void RemoveSelectedForTest()
    {
        _operatedNode = SelectedNode();
        _model.RemoveNode(_operatedNode);
        RefreshList();
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal void PersistSettingsForTest()
    {
        _model.WriteSettings(_settings);
        _settings.Save();
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SelectFirstForTest()
    {
        var hitIndex = _rows.FindIndex(static row => row.Node.IsLeaf);
        if (hitIndex >= 0)
        {
            _list.SelectedIndex = hitIndex;
        }
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal UsageHit? ActivateFirstForTest()
    {
        var row = _rows.FirstOrDefault(static item => item.Node.IsLeaf);
        if (row is null)
        {
            return null;
        }

        _list.SelectedIndex = _rows.IndexOf(row);
        _onJump(row.Node.Hit!);
        return row.Node.Hit;
    }

}
