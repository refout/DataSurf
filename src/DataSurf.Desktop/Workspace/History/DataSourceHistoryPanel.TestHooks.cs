using Avalonia.Controls;

namespace DataSurf.Desktop.Workspace.History;

internal sealed partial class DataSourceHistoryPanel : Window
{
    /// <summary>当前版本条数，自检回读用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int VersionCountForTest => _versions.Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal string? HintForTest => _hint.Text;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SelectForTest(int index)
    {
        if (index >= 0 && index < _versions.Count)
        {
            _list.SelectedIndex = index;
        }
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal Task RestoreCurrentForTestAsync() => RestoreSelectedAsync(overCurrent: true);

    // 仅供测试/自检使用：产品代码不得调用。
    internal Task RestoreNewForTestAsync() => RestoreSelectedAsync(overCurrent: false);

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ClearHistoryForTest() => ClearHistory();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void LoadForTest() => Load();

    /// <summary>当前历史条目指向的源文件是否已不存在（缺失分支）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool IsSourceMissingForTest =>
        !string.IsNullOrWhiteSpace(_filePath()) && !File.Exists(_filePath());

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool RestoreCurrentEnabledForTest => _restoreCurrentButton.IsEnabled;

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool RestoreNewEnabledForTest => _restoreNewButton.IsEnabled;

    /// <summary>上一次还原走的路径：none / current / new。自检回读用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string LastRestorePathForTest => _lastRestorePath;

}
