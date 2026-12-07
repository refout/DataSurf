using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DataSurf.Abstractions;
using DataSurf.Core.Actions;
using DataSurf.Core.Config;
using DataSurf.Core.Connections;

namespace DataSurf.Desktop.Connections.Dialog;
/// <summary>
/// 团队配置包：导出挑条目、导入先验签再逐项挑。凭据永远不进包，
/// 导入的连接首次连接时按“没有口令”处理，用户自己再输一次。
/// </summary>
internal sealed class ConfigPackWindow : Window
{
    private const string AppVersion = "1.0.0";

    private readonly ConnectionStore _connections;
    private readonly CustomActionStore _actions;
    private readonly StackPanel _list = new() { Spacing = 2 };
    private readonly TextBlock _status = new();
    private readonly Button _importButton = new();
    private readonly string _keyDirectory;

    private ConfigPayload? _incoming;
    private readonly List<(CheckBox Box, PackConnection Connection)> _incomingConnections = new();
    private readonly List<(CheckBox Box, CustomAction Action)> _incomingActions = new();

    public ConfigPackWindow(ConnectionStore connections, CustomActionStore actions, string dataDirectory)
    {
        _connections = connections;
        _actions = actions;
        _keyDirectory = dataDirectory;

        Title = "团队配置包";
        Width = 780;
        Height = 620;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _status.FontSize = 11;
        _status.Foreground = Palette.Muted;
        _status.TextWrapping = TextWrapping.Wrap;
        _status.Margin = new Thickness(0, 6, 0, 0);

        var export = new Button { Content = "导出配置包…" };
        export.Click += async (_, _) => await ExportAsync();
        _importButton.Content = "导入配置包…";
        _importButton.Click += async (_, _) => await PickImportAsync();
        var apply = new Button { Content = "导入选中项", IsVisible = false };
        apply.Click += (_, _) => ApplyImport();
        ToolTip.SetTip(apply, "只导入上面勾选的条目，未勾选的保持本机原样");

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(12, 12, 12, 8),
            Children = { export, _importButton },
        };

        var scroll = new ScrollViewer
        {
            Content = _list,
            Margin = new Thickness(12, 0, 12, 0),
        };

        var footer = new StackPanel
        {
            Margin = new Thickness(12, 8, 12, 12),
            Children = { apply, _status },
        };
        _apply = apply;

        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(header);
        root.Children.Add(footer);
        root.Children.Add(scroll);
        Content = root;

        ShowExportList();
    }

    private readonly Button _apply;

    /// <summary>导出视图：本机已有的连接与动作，勾上就进包。</summary>
    private void ShowExportList()
    {
        _incoming = null;
        _incomingConnections.Clear();
        _incomingActions.Clear();
        _list.Children.Clear();
        _apply.IsVisible = false;
        Title = "团队配置包 · 导出";

        _list.Children.Add(Section("连接（不含口令）"));
        var saved = _connections.List();
        foreach (var connection in saved)
        {
            var box = new CheckBox
            {
                Content = connection.Name + " · " + connection.ProviderId,
                IsChecked = true,
            };
            _list.Children.Add(box);
            _incomingConnections.Add((box, new PackConnection(
                connection.Id,
                connection.Name,
                connection.ProviderId,
                connection.ConnectionString,
                connection.Environment,
                connection.ReadOnly,
                connection.Tunnel,
                connection.Tls,
                connection.Proxy)));
        }

        if (saved.Count == 0)
        {
            _list.Children.Add(Hint("本机还没有保存的连接"));
        }

        _list.Children.Add(Section("动作"));
        var actions = _actions.List();
        foreach (var action in actions)
        {
            var box = new CheckBox { Content = action.Name + " · " + action.Scope, IsChecked = true };
            _list.Children.Add(box);
            _incomingActions.Add((box, action));
        }

        if (actions.Count == 0)
        {
            _list.Children.Add(Hint("本机还没有自定义动作"));
        }

        _status.Text = "导出后用同一密钥签名的包才显示“已验证”；跨机器导入要看来源是否可信";
        _status.Foreground = Palette.Muted;
    }

    private async Task ExportAsync()
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "导出配置包",
            SuggestedFileName = "datasurf-team.dspack",
            DefaultExtension = "dspack",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("DataSurf 配置包") { Patterns = new[] { "*.dspack" } },
            },
        });
        if (file?.TryGetLocalPath() is not { } path)
        {
            return;
        }

        var connections = _incomingConnections.Where(pair => pair.Box.IsChecked == true).Select(pair => new SavedConnection(
            pair.Connection.Id,
            pair.Connection.Name,
            pair.Connection.ProviderId,
            pair.Connection.ConnectionString,
            pair.Connection.Environment,
            pair.Connection.ReadOnly,
            pair.Connection.Tunnel,
            false,
            pair.Connection.Tls,
            pair.Connection.Proxy)).ToArray();
        var actions = _incomingActions.Where(pair => pair.Box.IsChecked == true).Select(pair => pair.Action).ToArray();
        var payload = ConfigPackage.BuildPayload(connections, actions);
        ConfigPackage.Save(path, payload, AppVersion, _keyDirectory);
        _status.Text = "已导出 " + connections.Length + " 个连接、" + actions.Length + " 个动作到 " + path
                       + "；签名密钥在本机 " + Path.Combine(_keyDirectory, "pack-key.pem");
        _status.Foreground = Palette.Success;
    }

    private async Task PickImportAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "导入配置包",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("DataSurf 配置包") { Patterns = new[] { "*.dspack", "*.txt" } },
            },
        });
        if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path)
        {
            return;
        }

        var result = ConfigPackage.Read(path, AppVersion, _keyDirectory);
        if (result.Status is ConfigPackStatus.BadSignature or ConfigPackStatus.RequiresNewer or ConfigPackStatus.Malformed)
        {
            _list.Children.Clear();
            _apply.IsVisible = false;
            _status.Text = result.Message;
            _status.Foreground = Palette.Error;
            return;
        }

        _incoming = result.Payload;
        ShowImportList(result);
    }

    /// <summary>导入视图：逐条给“新增/覆盖”和原值，勾选决定要不要动。</summary>
    private void ShowImportList(ConfigPackResult result)
    {
        _list.Children.Clear();
        _incomingConnections.Clear();
        _incomingActions.Clear();
        _apply.IsVisible = true;
        Title = "团队配置包 · 导入";

        _list.Children.Add(Section("连接"));
        foreach (var incoming in _incoming!.Connections)
        {
            var existing = _connections.Find(incoming.Id) ?? _connections.Find(incoming.Name);
            var label = incoming.Name + " · " + incoming.ProviderId
                        + (existing is null ? " · 新增" : " · 覆盖 " + existing.Name + "（" + existing.ProviderId + "）");
            var box = new CheckBox { Content = label, IsChecked = true };
            _list.Children.Add(box);
            _incomingConnections.Add((box, incoming));
        }

        _list.Children.Add(Section("动作"));
        foreach (var action in _incoming.Actions)
        {
            var existing = _actions.List().FirstOrDefault(item => item.Id == action.Id);
            var label = action.Name + (existing is null ? " · 新增" : " · 已有同名动作，覆盖");
            var box = new CheckBox { Content = label, IsChecked = true };
            _list.Children.Add(box);
            _incomingActions.Add((box, action));
        }

        _status.Text = result.Message + "。包内连接不含口令，导入后首次连接需要重新输入。";
        _status.Foreground = result.Status == ConfigPackStatus.Unsigned ? Palette.Error : Palette.Muted;
    }

    private void ApplyImport()
    {
        if (_incoming is null)
        {
            return;
        }

        var connections = 0;
        foreach (var (box, incoming) in _incomingConnections.Where(pair => pair.Box.IsChecked == true))
        {
            _connections.Save(new SavedConnection(
                incoming.Id,
                incoming.Name,
                incoming.ProviderId,
                incoming.ConnectionString,
                incoming.Environment,
                incoming.ReadOnly,
                incoming.Tunnel,
                false,
                incoming.Tls,
                incoming.Proxy));
            connections++;
        }

        var actions = 0;
        foreach (var (box, action) in _incomingActions.Where(pair => pair.Box.IsChecked == true))
        {
            _actions.Save(action);
            actions++;
        }

        _status.Text = "已导入 " + connections + " 个连接、" + actions + " 个动作；连接首次使用请补口令";
        _status.Foreground = Palette.Success;
        _apply.IsVisible = false;
    }

    private static TextBlock Section(string text) => new()
    {
        Text = text,
        FontSize = 11,
        Foreground = Palette.Faint,
        Margin = new Thickness(0, 10, 0, 4),
    };

    private static TextBlock Hint(string text) => new()
    {
        Text = text,
        FontSize = 11,
        Foreground = Palette.Faint,
    };
}
