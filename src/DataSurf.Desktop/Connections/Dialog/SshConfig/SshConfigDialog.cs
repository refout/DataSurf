using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DataSurf.Abstractions;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Connections.Dialog.SshConfig;

/// <summary>
/// 「SSH 配置」编辑器对话框：对应 DataGrip 的 SSH 配置设置窗（<c>SshConfigComboBox.edit(...)</c> 打开）。
/// 字段：主机 / 端口 / 用户名 / 认证方式 / 私钥文件 / 私钥口令；代理组（类型 / 代理主机 / 代理端口 /
/// 代理认证 / 用户名 / 口令）。取证见 docs/decompile/ssh-ssl.md §6.3、§9；编辑器按钮排布与表单项顺序
/// 在反编译中未取到，按证据边界落地，未证实项不在此编造。
/// </summary>
internal sealed partial class SshConfigDialog : Window
{
    private const double LabelWidth = 130;

    private readonly TextBox _host = new();
    private readonly TextBox _port = new() { Text = "22" };
    private readonly TextBox _user = new();
    private readonly ComboBox _auth = new()
    {
        ItemsSource = new[] { Ui.T("Password"), Ui.T("Private Key") },
        SelectedIndex = 0,
    };
    private readonly TextBox _password = new() { PasswordChar = '•' };
    private readonly TextBox _keyPath = new();
    private readonly TextBox _passphrase = new() { PasswordChar = '•' };
    private Control _passwordRow = null!;
    private Control _keyRow = null!;

    private readonly ComboBox _proxyKind = new()
    {
        ItemsSource = new[] { Ui.T("Proxy Type Direct"), Ui.T("Proxy Type HTTP"), Ui.T("Proxy Type SOCKS5") },
        SelectedIndex = 0,
    };
    private readonly TextBox _proxyHost = new();
    private readonly TextBox _proxyPort = new() { Text = "1080" };
    private readonly ComboBox _proxyAuthType = new()
    {
        ItemsSource = new[] { Ui.T("Proxy Auth None"), Ui.T("Proxy Auth User Password") },
        SelectedIndex = 0,
    };
    private readonly TextBox _proxyUser = new();
    private readonly TextBox _proxyPassword = new() { PasswordChar = '•' };
    private Control _proxyHostRow = null!;
    private Control _proxyCredentialsRow = null!;

    private readonly TextBlock _status = new()
    {
        FontSize = 11,
        Foreground = Palette.Error,
        IsVisible = false,
        TextWrapping = TextWrapping.Wrap,
    };

    /// <summary>确定后回传的配置条目；取消时为 null。</summary>
    public SshConfigEntry? ResultEntry { get; private set; }

    private readonly string? _existingId;

    internal SshConfigDialog(SshConfigEntry? existing)
    {
        Title = Ui.T("SSH Config Editor Title");
        Width = 480;
        Height = 560;
        CanResize = false;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        _existingId = existing?.Id;

        if (existing is { } entry)
        {
            _host.Text = entry.Host;
            _port.Text = entry.Port.ToString();
            _user.Text = entry.User ?? string.Empty;
            _auth.SelectedIndex = entry.UseKeyAuth ? 1 : 0;
            _password.Text = entry.Password ?? string.Empty;
            _keyPath.Text = entry.PrivateKeyPath ?? string.Empty;
            _passphrase.Text = entry.PrivateKeyPassphrase ?? string.Empty;
            if (entry.Proxy is { } proxy)
            {
                _proxyKind.SelectedIndex = proxy.Kind switch
                {
                    ProxyKind.Socks5 => 2,
                    ProxyKind.None => 0,
                    _ => 1,
                };
                _proxyHost.Text = proxy.Host;
                _proxyPort.Text = proxy.Port.ToString();
                _proxyAuthType.SelectedIndex = string.IsNullOrWhiteSpace(proxy.User) ? 0 : 1;
                _proxyUser.Text = proxy.User ?? string.Empty;
                _proxyPassword.Text = proxy.Password ?? string.Empty;
            }
        }

        _auth.SelectionChanged += (_, _) => UpdateAuth();
        _proxyKind.SelectionChanged += (_, _) => UpdateProxy();
        _proxyAuthType.SelectionChanged += (_, _) => UpdateProxy();

        _passwordRow = Row(Ui.T("Password"), _password);
        _keyRow = Group(
            WidePathRow(Ui.T("Private Key File"), _keyPath),
            Row(Ui.T("Private Key Passphrase (optional)"), _passphrase));

        _proxyHostRow = Pair(Ui.T("Proxy Host"), _proxyHost, Ui.T("Proxy Port"), _proxyPort);
        _proxyCredentialsRow = Pair(Ui.T("Proxy Username"), _proxyUser, Ui.T("Proxy Password"), _proxyPassword);

        var confirm = new Button { Content = Ui.T("OK"), IsDefault = true, MinWidth = 96 };
        var cancel = new Button { Content = Ui.T("Cancel"), IsCancel = true, MinWidth = 88 };
        confirm.Click += (_, _) => Save();
        cancel.Click += (_, _) => Close();

        Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 10,
            Children =
            {
                Pair(Ui.T("Host"), _host, Ui.T("Port"), _port),
                Row(Ui.T("Username"), _user),
                Row(Ui.T("SSH Auth Method"), _auth),
                _passwordRow,
                _keyRow,
                Section(
                    Ui.T("Proxy Group Title"),
                    WideRow(Ui.T("Proxy Type"), _proxyKind),
                    _proxyHostRow,
                    Row(Ui.T("Proxy Auth Type"), _proxyAuthType),
                    _proxyCredentialsRow),
                _status,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { cancel, confirm },
                },
            },
        };

        UpdateAuth();
        UpdateProxy();
    }

    /// <summary>打开编辑器；确定回传条目，取消回传 null。</summary>
    public static async Task<SshConfigEntry?> ShowAsync(Window owner, SshConfigEntry? existing)
    {
        var dialog = new SshConfigDialog(existing);
        await dialog.ShowDialog(owner);
        return dialog.ResultEntry;
    }

    private void UpdateAuth()
    {
        var keyAuth = _auth.SelectedIndex == 1;
        _passwordRow.IsVisible = !keyAuth;
        _keyRow.IsVisible = keyAuth;
    }

    private void UpdateProxy()
    {
        var direct = _proxyKind.SelectedIndex == 0;
        var noAuth = _proxyAuthType.SelectedIndex == 0;
        _proxyHostRow.IsEnabled = !direct;
        _proxyAuthType.IsEnabled = !direct;
        _proxyCredentialsRow.IsEnabled = !direct && !noAuth;
    }

    private void Save()
    {
        var host = Blank(_host.Text) ? string.Empty : _host.Text!.Trim();
        var port = ParsePort(_port.Text, 22);
        var user = Blank(_user.Text) ? null : _user.Text!.Trim();
        var useKey = _auth.SelectedIndex == 1;
        var password = Blank(_password.Text) ? null : _password.Text;
        var keyPath = Blank(_keyPath.Text) ? null : _keyPath.Text!.Trim();
        var passphrase = Blank(_passphrase.Text) ? null : _passphrase.Text;

        if (host.Length == 0)
        {
            Fail(Ui.T("SSH Config Error Host"));
            return;
        }

        if (useKey && keyPath is null)
        {
            Fail(Ui.T("SSH Config Error Key"));
            return;
        }

        if (!useKey && password is null)
        {
            Fail(Ui.T("SSH Config Error Password"));
            return;
        }

        ProxyOptions? proxy = null;
        if (_proxyKind.SelectedIndex != 0)
        {
            var kind = _proxyKind.SelectedIndex == 2 ? ProxyKind.Socks5 : ProxyKind.HttpConnect;
            var authUser = _proxyAuthType.SelectedIndex == 1 && !Blank(_proxyUser.Text) ? _proxyUser.Text!.Trim() : null;
            var authPassword = authUser is not null && !Blank(_proxyPassword.Text) ? _proxyPassword.Text : null;
            proxy = new ProxyOptions(
                kind,
                Blank(_proxyHost.Text) ? string.Empty : _proxyHost.Text!.Trim(),
                ParsePort(_proxyPort.Text, 1080),
                authUser,
                authPassword);
        }

        ResultEntry = new SshConfigEntry(
            _existingId ?? SshConfigEntry.NewId(),
            host,
            port,
            user,
            useKey,
            useKey ? null : password,
            useKey ? keyPath : null,
            passphrase,
            proxy);
        Close();
    }

    private void Fail(string message)
    {
        _status.Text = message;
        _status.IsVisible = true;
    }

    private static bool Blank(string? text) => string.IsNullOrWhiteSpace(text);

    private static int ParsePort(string? text, int fallback) =>
        int.TryParse(text, out var port) && port > 0 ? port : fallback;

    private static StackPanel Group(params Control[] children)
    {
        var panel = new StackPanel { Spacing = 8 };
        foreach (var child in children)
        {
            panel.Children.Add(child);
        }

        return panel;
    }

    private static Control Section(string title, params Control[] children)
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.Text,
        });
        foreach (var child in children)
        {
            panel.Children.Add(child);
        }

        return panel;
    }

    private static TextBlock MakeLabel(string text) => new()
    {
        Text = text,
        FontSize = 12,
        Foreground = Palette.Muted,
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Right,
    };

    private static Control Row(string label, Control field)
    {
        field.VerticalAlignment = VerticalAlignment.Center;
        var grid = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions(LabelWidth + ",*"),
        };
        var labelBlock = MakeLabel(label);
        Avalonia.Controls.Grid.SetColumn(labelBlock, 0);
        Avalonia.Controls.Grid.SetColumn(field, 1);
        grid.Children.Add(labelBlock);
        grid.Children.Add(field);
        return grid;
    }

    private static Control WideRow(string label, Control field) => Row(label, field);

    private static Control Pair(string leftLabel, Control left, string rightLabel, Control right)
    {
        left.VerticalAlignment = VerticalAlignment.Center;
        right.VerticalAlignment = VerticalAlignment.Center;
        var grid = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions(LabelWidth + ",*,Auto,120"),
        };
        var firstLabel = MakeLabel(leftLabel);
        Avalonia.Controls.Grid.SetColumn(firstLabel, 0);
        Avalonia.Controls.Grid.SetColumn(left, 1);
        grid.Children.Add(firstLabel);
        grid.Children.Add(left);

        var secondLabel = MakeLabel(rightLabel);
        secondLabel.Margin = new Thickness(8, 0, 8, 0);
        Avalonia.Controls.Grid.SetColumn(secondLabel, 2);
        Avalonia.Controls.Grid.SetColumn(right, 3);
        grid.Children.Add(secondLabel);
        grid.Children.Add(right);
        return grid;
    }

    private Control WidePathRow(string label, TextBox field)
    {
        var browse = new Button
        {
            Content = Ui.T("Browse"),
            Height = 32,
            MinHeight = 32,
            Padding = new Thickness(12, 0),
        };
        browse.Click += async (_, _) =>
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = label,
                AllowMultiple = false,
            });
            if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
            {
                field.Text = path;
            }
        };

        var line = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(browse, Dock.Right);
        line.Children.Add(browse);
        field.Margin = new Thickness(0, 0, 8, 0);
        line.Children.Add(field);
        return Row(label, line);
    }

    // ---- 自检 / 无头测试钩子 ----
    internal TextBox HostForTest => _host;

    internal TextBox PortForTest => _port;

    internal TextBox UserForTest => _user;

    internal ComboBox AuthForTest => _auth;

    internal TextBox PasswordForTest => _password;

    internal TextBox KeyPathForTest => _keyPath;

    internal TextBox PassphraseForTest => _passphrase;

    internal ComboBox ProxyKindForTest => _proxyKind;

    internal TextBox ProxyHostForTest => _proxyHost;

    internal TextBox ProxyPortForTest => _proxyPort;

    internal ComboBox ProxyAuthTypeForTest => _proxyAuthType;

    internal TextBox ProxyUserForTest => _proxyUser;

    internal TextBox ProxyPasswordForTest => _proxyPassword;

    internal Control ProxyHostRowForTest => _proxyHostRow;

    internal Control ProxyCredentialsRowForTest => _proxyCredentialsRow;

    internal SshConfigEntry? ResultEntryForTest => ResultEntry;

    internal void SaveForTest() => Save();
}
