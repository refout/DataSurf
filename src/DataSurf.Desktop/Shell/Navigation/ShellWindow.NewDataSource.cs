namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// "新建数据源"向导入口：驱动选择 → 既有连接表单填参/测试 → 落盘后刷新左侧连接列表。
/// 表单与持久化分别复用 <see cref="ConnectDialog"/> 与 <see cref="Core.Connections.ConnectionStore"/>。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>打开新建数据源向导；保存成功后回调刷新结构树与状态栏。</summary>
    private async Task ShowNewDataSourceWizardAsync()
    {
        await NewDataSourceWizard.ShowAsync(
            this,
            _providers,
            SavedConnections().Select(static connection => connection.Name).ToArray(),
            saved =>
            {
                _tree.ShowSavedConnections(SavedConnections());
                SetStatus("数据源已保存：" + saved.Name);
            });
    }
}
