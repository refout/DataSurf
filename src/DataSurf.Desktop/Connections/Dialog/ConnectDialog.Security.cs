using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using DataSurf.Abstractions;
using DataSurf.Desktop.Localization;
using DataSurf.Desktop.Connections.Dialog.SshConfig;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>
/// SSH/SSL 分页。取证口径见 docs/decompile/ssh-ssl.md：
/// 外层 <c>GridLayoutManager(4, 4)</c>（§1，DataSourceSshSslPanel.java:91,144,93-100）；
/// SSH 子面板 3×3（§3，DataSourceSshPanel.java:53,69-77），设置子面板 2×3（§3.1）；
/// SSL 面板 7×4（§2，DataSourceSshSslPanel.java:99），truststore 组 1×4（§2，:130-140）。
/// </summary>
internal sealed partial class ConnectDialog
{
    // ---- SSH 面板（§3，DataSourceSshPanel）----
    private readonly CheckBox _useSsh = new() { Content = Ui.T("Use SSH Tunnel"), FontSize = 12 };
    // 配置选择器：条目列表收在 _sshConfigs；摘要 `用户@主机:端口 认证方式`，无配置显示空占位。
    private readonly ComboBox _sshConfigBox = new()
    {
        PlaceholderText = Ui.T("SSH Config Empty Summary"),
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };
    private readonly Button _sshBrowseButton = new()
    {
        Height = 32,
        MinHeight = 32,
        MinWidth = 32,
        Padding = new Thickness(8, 0),
        HorizontalContentAlignment = HorizontalAlignment.Center,
        VerticalContentAlignment = VerticalAlignment.Center,
    };
    private readonly Button _sshCopyButton = new()
    {
        Height = 32,
        MinHeight = 32,
        MinWidth = 32,
        Padding = new Thickness(8, 0),
        IsEnabled = false,
        HorizontalContentAlignment = HorizontalAlignment.Center,
        VerticalContentAlignment = VerticalAlignment.Center,
    };
    private readonly TextBox _sshLocalPort = new();
    private readonly TextBlock _sshErrorLabel = new() { FontSize = 11, Foreground = Palette.Error, IsVisible = false };
    private Control _sshSettingsPanel = null!;

    // ---- SSL 面板（§2，DataSourceSshSslPanel.mySslPanel）----
    private readonly CheckBox _useSsl = new() { Content = Ui.T("Use SSL"), FontSize = 12 };
    private readonly Button _sslCopyFromLink = CreateLinkButton(Ui.T("Copy From"), HorizontalAlignment.Left);
    private readonly TextBox _caCertField = new();
    private readonly CheckBox _ideStoreBox = new() { Content = Ui.T("IDE") };
    private readonly CheckBox _javaStoreBox = new() { Content = Ui.T("Java") };
    private readonly CheckBox _systemStoreBox = new() { Content = Ui.T("System") };
    private readonly TextBox _clientCertField = new();
    private readonly TextBox _clientKeyField = new();
    private readonly TextBox _clientKeyPassphrase = new()
    {
        PasswordChar = '•',
        PlaceholderText = Ui.T("Password Hidden"),
    };
    private readonly ComboBox _passphraseStorage = new()
    {
        ItemsSource = new[]
        {
            Ui.T("Connect Dialog Storage Never"),
            Ui.T("Connect Dialog Storage Memory"),
            Ui.T("Connect Dialog Storage Session"),
            Ui.T("Connect Dialog Storage Permanent"),
        },
        SelectedIndex = 3,
        Width = ConnectDialogParity.SecondFieldWidth,
        HorizontalAlignment = HorizontalAlignment.Left,
    };
    private readonly ComboBox _sslModeBox = new()
    {
        ItemsSource = new[]
        {
            Ui.T("SSL Mode Require"),
            Ui.T("SSL Mode Verify CA"),
            Ui.T("SSL Mode Full Verification"),
        },
        SelectedIndex = 1,
    };
    private Control _sslPanel = null!;

    private ScrollViewer BuildSecurityPage()
    {
        ToolTip.SetTip(_sshBrowseButton, Ui.T("Browse"));
        ToolTip.SetTip(_sshCopyButton, Ui.T("Copy"));
        _sshSettingsPanel = BuildSshSettingsPanel();
        _sslPanel = BuildSslPanel();

        // 外层 4×4（§1）：行 0 SSH 面板；行 1 分隔线；行 2 SSL 勾选 + 复制链接；行 3 SSL 面板。
        var outer = new Avalonia.Controls.Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto"),
        };
        var sshPanel = BuildSshPanel();
        var separator = new Border
        {
            Height = 1,
            Background = Palette.Border,
            Margin = new Thickness(0, ConnectDialogParity.DefaultVGap, 0, ConnectDialogParity.DefaultVGap),
        };
        var sslHeader = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
        };
        Avalonia.Controls.Grid.SetColumn(_useSsl, 0);
        Avalonia.Controls.Grid.SetColumn(_sslCopyFromLink, 1);
        sslHeader.Children.Add(_useSsl);
        sslHeader.Children.Add(_sslCopyFromLink);

        Avalonia.Controls.Grid.SetRow(sshPanel, 0);
        Avalonia.Controls.Grid.SetRow(separator, 1);
        Avalonia.Controls.Grid.SetRow(sslHeader, 2);
        Avalonia.Controls.Grid.SetRow(_sslPanel, 3);
        outer.Children.Add(sshPanel);
        outer.Children.Add(separator);
        outer.Children.Add(sslHeader);
        outer.Children.Add(_sslPanel);

        _useSsh.IsCheckedChanged += (_, _) => UpdateSshPanel();
        _useSsl.IsCheckedChanged += (_, _) => UpdateSslPanel();
        UpdateSshPanel();
        UpdateSslPanel();

        return Page(outer);
    }

    /// <summary>SSH 勾选联动（§4，DataSourceSshPanel.java:210）：设置区随勾选启用；取消勾选执行 disableAndClear。</summary>
    private void UpdateSshPanel()
    {
        var enabled = _useSsh.IsChecked == true;
        _sshSettingsPanel.IsEnabled = enabled;
        if (!enabled)
        {
            // §4（DataSourceSshPanel.java:191-200）：配置下拉清空选中，本地端口清空；条目列表保留在内存。
            _sshConfigBox.SelectedItem = null;
            _sshLocalPort.Text = string.Empty;
        }

        _sshCopyButton.IsEnabled = SelectedSshConfig is not null;
    }

    /// <summary>当前下拉选中的配置条目。</summary>
    private SshConfigEntry? SelectedSshConfig => _sshConfigBox.SelectedItem as SshConfigEntry;

    private void RefreshSshConfigBox(SshConfigEntry? selected)
    {
        _sshConfigBox.ItemsSource = _sshConfigs;
        _sshConfigBox.SelectedItem = selected;
        _sshCopyButton.IsEnabled = selected is not null;
    }

    /// <summary>
    /// 下拉摘要：用户@主机:端口 认证方式。条目为空时返回空占位，
    /// 避免下拉选中框/回收容器以 null 调模板时裸解引用导致进程崩溃。
    /// </summary>
    private static string BuildSshSummary(SshConfigEntry? entry)
    {
        if (entry is null)
        {
            return string.Empty;
        }

        var auth = (entry.UseKeyAuth ? Ui.T("Private Key") : Ui.T("Password")).TrimEnd(':', '：');
        var user = string.IsNullOrWhiteSpace(entry.User) ? string.Empty : entry.User + "@";
        var host = string.IsNullOrWhiteSpace(entry.Host) ? string.Empty : entry.Host;
        return $"{user}{host}:{entry.Port} {auth}";
    }

    /// <summary>打开「SSH 配置」编辑器：编辑选中条目，或新增一份配置。</summary>
    private async Task OpenSshConfigEditorAsync()
    {
        var selected = SelectedSshConfig;
        var edited = await SshConfigDialog.ShowAsync(this, selected);
        if (edited is null)
        {
            return;
        }

        if (selected is not null)
        {
            var index = _sshConfigs.IndexOf(selected);
            if (index >= 0)
            {
                _sshConfigs[index] = edited;
            }
        }
        else
        {
            _sshConfigs.Add(edited);
        }

        RefreshSshConfigBox(edited);
    }

    /// <summary>复制当前配置为新条目（对标 duplicateSshConfig()，证据 §6.3）。</summary>
    private void DuplicateSelectedSshConfig()
    {
        var selected = SelectedSshConfig;
        if (selected is null)
        {
            return;
        }

        var clone = new SshConfigEntry(
            SshConfigEntry.NewId(),
            selected.Host,
            selected.Port,
            selected.User,
            selected.UseKeyAuth,
            selected.Password,
            selected.PrivateKeyPath,
            selected.PrivateKeyPassphrase,
            selected.Proxy);
        _sshConfigs.Add(clone);
        RefreshSshConfigBox(clone);
    }

    /// <summary>SSL 勾选联动（§4，DataSourceSshSslPanel.java:265-266）：面板随勾选启用，复制链接随勾选可见；当前驱动不支持 TLS 时整组置灰并取消勾选。</summary>
    private void UpdateSslPanel()
    {
        var canTls = SupportsTls(ProviderId);
        _useSsl.IsEnabled = canTls;
        if (!canTls && _useSsl.IsChecked == true)
        {
            _useSsl.IsChecked = false;
        }

        var enabled = canTls && _useSsl.IsChecked == true;
        _sslPanel.IsEnabled = enabled;
        _sslCopyFromLink.IsVisible = enabled;
    }

    /// <summary>SSH 面板（§3，3×3）：勾选框、设置子面板、不可达错误提示。</summary>
    private Control BuildSshPanel()
    {
        var panel = new Avalonia.Controls.Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
        };
        Avalonia.Controls.Grid.SetRow(_useSsh, 0);
        Avalonia.Controls.Grid.SetRow(_sshSettingsPanel, 1);
        Avalonia.Controls.Grid.SetRow(_sshErrorLabel, 2);
        panel.Children.Add(_useSsh);
        panel.Children.Add(_sshSettingsPanel);
        panel.Children.Add(_sshErrorLabel);
        return panel;
    }

    /// <summary>
    /// SSH 设置子面板（§3.1）：仅「配置下拉 + `...` 浏览 + 复制按钮」与「本地端口」两行；
    /// 隧道主机/端口/用户名/认证/私钥与代理参数收在独立编辑器对话框（SshConfigDialog），不在本页内联。
    /// </summary>
    private Control BuildSshSettingsPanel()
    {
        _sshConfigBox.ItemTemplate = new FuncDataTemplate<SshConfigEntry?>((entry, _) =>
            new TextBlock
            {
                Text = entry is null ? string.Empty : BuildSshSummary(entry),
                VerticalAlignment = VerticalAlignment.Center,
            },
            supportsRecycling: true);

        _sshBrowseButton.Content = Icons.View("more", 16, Palette.Muted);
        _sshCopyButton.Content = Icons.View("copy", 16, Palette.Muted);
        _sshBrowseButton.Click += (_, _) => _ = OpenSshConfigEditorAsync();
        _sshCopyButton.Click += (_, _) => DuplicateSelectedSshConfig();

        var configRow = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions(SshSslLabelWidth + ",*,Auto,Auto"),
        };
        var configLabel = MakeLabel(Ui.T("SSH Configuration"));
        Avalonia.Controls.Grid.SetColumn(configLabel, 0);
        Avalonia.Controls.Grid.SetColumn(_sshConfigBox, 1);
        Avalonia.Controls.Grid.SetColumn(_sshBrowseButton, 2);
        Avalonia.Controls.Grid.SetColumn(_sshCopyButton, 3);
        configRow.Children.Add(configLabel);
        configRow.Children.Add(_sshConfigBox);
        configRow.Children.Add(_sshBrowseButton);
        configRow.Children.Add(_sshCopyButton);

        var panel = Group(
            configRow,
            WideRow(Ui.T("Local Port"), _sshLocalPort));
        return panel;
    }

    /// <summary>SSL 面板（§2，7×4）：CA 文件、信任库组、客户端证书/密钥、密钥口令、模式、尾部间隔。</summary>
    private Control BuildSslPanel()
    {
        var trustStoreRow = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions(
                SshSslLabelWidth + ",*,*,*"),
        };
        var trustStoreLabel = MakeLabel(Ui.T("Use Truststore"));
        Avalonia.Controls.Grid.SetColumn(trustStoreLabel, 0);
        Avalonia.Controls.Grid.SetColumn(_ideStoreBox, 1);
        Avalonia.Controls.Grid.SetColumn(_javaStoreBox, 2);
        Avalonia.Controls.Grid.SetColumn(_systemStoreBox, 3);
        trustStoreRow.Children.Add(trustStoreLabel);
        trustStoreRow.Children.Add(_ideStoreBox);
        trustStoreRow.Children.Add(_javaStoreBox);
        trustStoreRow.Children.Add(_systemStoreBox);

        var spacer = new Border { Height = ConnectDialogParity.DefaultVGap };

        var panel = Group(
            WidePathRow(Ui.T("CA File"), _caCertField),
            trustStoreRow,
            WidePathRow(Ui.T("Client Certificate"), _clientCertField),
            WidePathRow(Ui.T("Client Key"), _clientKeyField),
            BuildPassphraseRow(),
            WideRow(Ui.T("Mode"), _sslModeBox),
            spacer);
        return panel;
    }

    /// <summary>密钥口令复合组件（§2 行 4，1×4）：口令框 + 保存方式下拉。</summary>
    private Control BuildPassphraseRow()
    {
        var grid = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions(
                SshSslLabelWidth + ",*,Auto," + ConnectDialogParity.SecondFieldWidth),
        };
        var passphraseLabel = MakeLabel(Ui.T("Client Key Password"));
        Avalonia.Controls.Grid.SetColumn(passphraseLabel, 0);
        Avalonia.Controls.Grid.SetColumn(_clientKeyPassphrase, 1);
        var storageLabel = MakeLabel(Ui.T("Save Label"));
        Avalonia.Controls.Grid.SetColumn(storageLabel, 2);
        Avalonia.Controls.Grid.SetColumn(_passphraseStorage, 3);
        grid.Children.Add(passphraseLabel);
        grid.Children.Add(_clientKeyPassphrase);
        grid.Children.Add(storageLabel);
        grid.Children.Add(_passphraseStorage);
        return grid;
    }

    private const double SshSslLabelWidth = 140;

    /// <summary>本页标签列加宽（64→140），避免中文标签截断；其余页面仍用共享 64px 列。</summary>
    private static Control WideRow(string label, Control field)
    {
        field.VerticalAlignment = VerticalAlignment.Center;
        var grid = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions(SshSslLabelWidth + ",*"),
        };
        var labelBlock = MakeLabel(label);
        Avalonia.Controls.Grid.SetColumn(labelBlock, 0);
        Avalonia.Controls.Grid.SetColumn(field, 1);
        grid.Children.Add(labelBlock);
        grid.Children.Add(field);
        return grid;
    }

    /// <summary>文件路径一行：文本框加浏览按钮，选完回填绝对路径。</summary>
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
        return WideRow(label, line);
    }
}
