using DataSurf.Core.History;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Workspace;

namespace DataSurf.Desktop.Shell;

/// <summary>
/// SQL 编辑器本地历史：保存 / 执行时留快照，面板列出、预览、双击回滚到编辑器；
/// 快照经 <see cref="EditorHistoryStore"/> 落盘，跨重启保留。
/// </summary>
internal sealed partial class ShellWindow
{
    private string CurrentHistorySource() =>
        _activeQuery?.FilePath ?? ("doc:" + (_activeQuery?.Title ?? "untitled"));

    private void SnapshotEditorHistory() =>
        _editorHistory.Snapshot(CurrentHistorySource(), _editor.Text ?? string.Empty);

    private void ShowLocalHistory()
    {
        var source = CurrentHistorySource();
        var window = new LocalHistoryWindow(_editorHistory, source, content =>
        {
            _editor.Text = content;
            StashActiveQuery();
        });
        window.Show(this);
    }

    internal void SnapshotEditorHistoryForTest(string source, string content) =>
        _editorHistory.Snapshot(source, content);

    internal int LocalHistoryCountForTest(string source) => _editorHistory.List(source).Count;

    internal string? LocalHistoryContentForTest(string source, string id) =>
        _editorHistory.Read(source, id);

    internal void ShowLocalHistoryForTest() => ShowLocalHistory();

    internal EditorHistoryStore EditorHistoryForTest => _editorHistory;

    internal UiSettings SettingsForTest => _settings;
}
