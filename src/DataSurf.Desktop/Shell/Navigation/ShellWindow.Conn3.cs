using DataSurf.Abstractions;
using DataSurf.Core.Actions;
using DataSurf.Core.Connections;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// B-EMPTY-DEMO / B-LINKED / B-SCRIPTDIR 批次的外壳接线：
/// 空状态入口、示例库装配、链接数据源面板与脚本目录导航窗都挂在主窗口分部类上，
/// 执行仍走既有会话与控制台管道，不另起假会话。
/// </summary>
internal sealed partial class ShellWindow
{
    private EmptyStatePanel? _emptyStatePanel;

    /// <summary>自检回读空状态面板实例。</summary>
    internal EmptyStatePanel EmptyStatePanelForTest => _emptyStatePanel!;

    private EmptyStatePanel BuildEmptyStatePanel()
    {
        _emptyStatePanel = new EmptyStatePanel { IsVisible = false };
        _emptyStatePanel.Activated += async link => await HandleEmptyStateLinkAsync(link);
        return _emptyStatePanel;
    }

    /// <summary>按当前是否已有连接/已保存数据源刷新空状态入口的显隐。</summary>
    internal void RefreshEmptyStateVisibility()
    {
        if (_emptyStatePanel is null)
        {
            return;
        }

        _emptyStatePanel.IsVisible = _session is null && SavedConnections().Count == 0;
    }

    private async Task HandleEmptyStateLinkAsync(EmptyStateLink link)
    {
        if (link.Kind == "new")
        {
            await OpenNewProviderDialogAsync(link.Provider);
            return;
        }

        await OpenDemoDataSourceAsync(link.Provider);
    }

    private async Task OpenNewProviderDialogAsync(string providerId)
    {
        var result = await ConnectDialog.ShowAsync(
            this,
            _providers,
            providerId,
            existingNames: SavedConnections().Select(static connection => connection.Name).ToArray());
        if (result?.Profile is { } profile)
        {
            await ConnectAsync(profile with { ReadOnly = _readOnly.IsChecked == true });
        }
    }

    private async Task OpenDemoDataSourceAsync(string provider)
    {
        if (provider == "sqlite")
        {
            var seed = await DemoSeeder.EnsureSeededAsync(OpenDemoSessionForTestAsync, force: false);
            var demoProfile = new ConnectionProfile("sqlite", DemoSeeder.DemoConnectionName, seed.ConnectionString);
            RememberConnection(demoProfile);
            await ConnectAsync(demoProfile);
            return;
        }

        // MySQL / PostgreSQL 示例库：自检现场给了 DS_CONN 就落一条探测连接直接打开；
        // 没有现场连接串时回到新建对话框，不弹假提示。
        var connectionString = Environment.GetEnvironmentVariable("DS_CONN");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            await OpenNewProviderDialogAsync(provider);
            return;
        }

        var providerId = Environment.GetEnvironmentVariable("DS_PROVIDER") ?? provider;
        var profile = new ConnectionProfile(providerId, "示例库-" + provider, connectionString);
        RememberConnection(profile);
        await ConnectAsync(profile);
    }

    /// <summary>自检/装配用：按连接定义开一个临时会话，不进外壳会话表。</summary>
    internal Task<IDbSession> OpenDemoSessionForTestAsync(ConnectionProfile profile) => OpenWithTimeoutAsync(profile);

    /// <summary>自检钩子：链接面板按连接名取会话，复用已开会话或开临时会话。</summary>
    internal Task<(IDbSession Session, bool Owned)> OpenLinkedSessionForTestAsync(string connectionName) =>
        OpenLinkedSessionAsync(connectionName);

    private async Task<(IDbSession Session, bool Owned)> OpenLinkedSessionAsync(string connectionName)
    {
        if (_openSessions.TryGetValue(connectionName, out var openSession))
        {
            return (openSession, false);
        }

        var profile = ConnectionStore.Default.ToProfile(connectionName);
        var session = await OpenWithTimeoutAsync(profile);
        return (session, true);
    }

    /// <summary>打开链接数据源 / DDL 映射面板。</summary>
    internal void OpenLinkedDataSourcePanel()
    {
        var panel = new LinkedDataSourcePanel(SavedConnections(), OpenLinkedSessionAsync, LinkedMappingStore.Default);
        panel.NavigateRequested += name =>
        {
            var saved = SavedConnections()
                .FirstOrDefault(connection => connection.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (saved is not null)
            {
                _ = ActivateDataSourceAsync(saved);
            }
        };
        panel.CreateDataSourceRequested = CreateDataSourceFromMapping;
        panel.Show(this);
    }

    /// <summary>打开脚本目录导航窗：分组列出真实动作，运行交回控制台管道。</summary>
    internal void OpenScriptDirectoryWindow()
    {
        var window = new ScriptDirectoryWindow(CustomActionStore.Default.List())
        {
            RunAction = action => RunActionAsync(action, null),
        };
        window.Show(this);
    }
}
