using DataSurf.Core.Connections;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 临时连接另存为已保存数据源：无对应已保存数据源时打开「数据源和驱动程序」对话框，
/// 按当前临时连接预填主机/端口/库。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>
    /// 临时连接没有对应已保存数据源时，打开「数据源和驱动程序」对话框，
    /// 按当前临时连接预填主机/端口/库，供用户另存为已保存数据源。
    /// </summary>
    private async Task OpenSaveAsDataSourceAsync()
    {
        RecordEntryDialogForTest("SaveAsDataSource");
        if (SaveAsDataSourceOpenerForTest is { } opener)
        {
            await opener(_profile);
            return;
        }

        var providerId = _profile?.ProviderId ?? (_providers.FirstOrDefault()?.Id ?? "postgres");
        var result = await ConnectDialog.ShowAsync(
            this,
            _providers,
            providerId,
            last: _profile,
            existingNames: SavedConnections().Select(static connection => connection.Name).ToArray());
        if (result?.Profile is not { } profile)
        {
            return;
        }

        var saved = ToSaved(profile, string.Empty);
        ConnectionStore.Default.Save(
            saved with { SavePassword = profile.SavePassword },
            sshPassword: profile.Tunnel?.Password,
            proxyPassword: profile.Proxy?.Password,
            saveDatabasePassword: profile.SavePassword);
        RefreshSavedConnections();
    }
}
