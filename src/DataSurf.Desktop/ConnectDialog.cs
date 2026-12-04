using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DataSurf.Abstractions;

namespace DataSurf.Desktop;

/// <summary>
/// 连接对话框：按数据源类型给字段，用户只填主机、端口、库名这类值，
/// 连接串由对话框拼，不要求手写分号串。
/// </summary>
internal sealed class ConnectDialog : Window
{
    private readonly IReadOnlyList<ProviderDescriptor> _providers;
    private readonly IReadOnlyList<string> _existingNames;
    private readonly string _dialogTitle;
    private readonly ComboBox _providerBox;
    private readonly TextBox _name;
    private readonly CheckBox _allowAgent = new() { Content = "允许智能体访问", FontSize = 12, IsChecked = true };
    private readonly CheckBox _readOnly = new() { Content = "只读连接", FontSize = 12 };
    private readonly ComboBox _connectTimeout = new()
    {
        ItemsSource = new[] { "跟随设置", "5 秒", "15 秒", "30 秒", "60 秒" },
        SelectedIndex = 0,
    };
    private readonly ComboBox _commandTimeout = new()
    {
        ItemsSource = new[] { "跟随设置", "30 秒", "60 秒", "300 秒", "不限" },
        SelectedIndex = 0,
    };
    private readonly ComboBox _timeZone = new()
    {
        ItemsSource = TimeZoneCatalog.Names,
        SelectedIndex = 0,
    };
    private readonly StackPanel _postgres;
    private readonly StackPanel _sqlite;
    private readonly StackPanel _redis;
    private readonly TextBlock _error;
    private readonly TextBox _host = new() { Text = "localhost" };
    private readonly TextBox _port = new() { Text = "5432" };
    private readonly TextBox _database = new() { Text = "postgres" };
    private readonly TextBox _user = new() { Text = "postgres" };
    private readonly TextBox _password = new() { PasswordChar = '•' };
    private readonly TextBox _file = new() { PlaceholderText = "例如 D:\\data\\app.db" };
    private readonly TextBox _redisHost = new() { Text = "localhost" };
    private readonly TextBox _redisPort = new() { Text = "6379" };
    private readonly TextBox _redisPassword = new() { PasswordChar = '•' };
    private readonly TextBox _redisDatabase = new() { Text = "0" };

    // 隧道
    private readonly CheckBox _useTunnel = new() { Content = "经 SSH 跳板机", FontSize = 12 };
    private readonly TextBox _sshHost = new() { PlaceholderText = "跳板机地址" };
    private readonly TextBox _sshPort = new() { Text = "22" };
    private readonly TextBox _sshUser = new();
    private readonly ComboBox _sshAuth = new()
    {
        ItemsSource = new[] { "口令", "私钥文件" },
        SelectedIndex = 0,
    };
    private readonly TextBox _sshPassword = new() { PasswordChar = '•' };
    private readonly TextBox _sshKeyPath = new() { PlaceholderText = "例如 C:\\Users\\me\\.ssh\\id_ed25519" };
    private readonly TextBox _sshPassphrase = new() { PasswordChar = '•' };
    private readonly CheckBox _sshMfa = new() { Content = "多因素（键盘交互）", FontSize = 12 };
    private readonly TextBox _sshOtp = new() { PasswordChar = '•', PlaceholderText = "动态验证码（如 6 位数字）" };
    private readonly Control _sshPasswordRow;
    private readonly Control _sshKeyRow;

    // TLS
    private readonly CheckBox _useTls = new() { Content = "启用 TLS", FontSize = 12 };
    private readonly ComboBox _tlsMode = new()
    {
        ItemsSource = new[] { "优先（可回退明文）", "要求加密", "完全校验" },
        SelectedIndex = 2,
    };
    private readonly TextBox _rootCert = new() { PlaceholderText = "根证书文件（完全校验时用于自签证书）" };
    private readonly TextBox _clientCert = new() { PlaceholderText = "客户端证书（可选）" };
    private readonly TextBox _clientKey = new() { PlaceholderText = "客户端私钥（可选）" };

    // 代理
    private readonly CheckBox _useProxy = new() { Content = "经代理", FontSize = 12 };
    private readonly ComboBox _proxyKind = new()
    {
        ItemsSource = new[] { "SOCKS5", "HTTP CONNECT" },
        SelectedIndex = 0,
    };
    private readonly TextBox _proxyHost = new() { PlaceholderText = "代理地址" };
    private readonly TextBox _proxyPort = new() { Text = "1080" };
    private readonly TextBox _proxyUser = new();
    private readonly TextBox _proxyPassword = new() { PasswordChar = '•' };
    private readonly StackPanel _sshFields;
    private readonly StackPanel _tlsFields;
    private readonly StackPanel _proxyFields;
    private readonly Expander _transportExpander;

    public ConnectDialog(
        IReadOnlyList<ProviderDescriptor> providers,
        string? defaultProvider = null,
        ConnectionProfile? last = null,
        IReadOnlyList<string>? existingNames = null,
        string? title = null,
        string? submitText = null)
    {
        _providers = providers;
        _existingNames = existingNames ?? Array.Empty<string>();
        _dialogTitle = title ?? "连接到数据源";
        Title = _dialogTitle;
        Width = 600;
        Height = 660;
        MinHeight = 480;
        CanResize = true;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _providerBox = new ComboBox
        {
            ItemsSource = providers,
            ItemTemplate = new FuncDataTemplate<ProviderDescriptor>((provider, _) => new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    ProviderBrand.View(provider.Id, 14),
                    new TextBlock
                    {
                        Text = provider.DisplayName,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            }, supportsRecycling: true),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            SelectedIndex = 0,
        };

        if (defaultProvider is not null)
        {
            for (var i = 0; i < providers.Count; i++)
            {
                if (providers[i].Id.Equals(defaultProvider, StringComparison.OrdinalIgnoreCase))
                {
                    _providerBox.SelectedIndex = i;
                }
            }
        }

        _name = new TextBox { Text = "本地", PlaceholderText = "连接名", HorizontalAlignment = HorizontalAlignment.Stretch };

        _postgres = Group(
            Pair("主机", _host, "端口", _port, 150),
            Row("数据库", _database),
            Pair("用户名", _user, "密码", _password, 150));
        _sqlite = Group(Row("数据库文件", _file));
        _redis = Group(
            Pair("主机", _redisHost, "端口", _redisPort, 150),
            Pair("密码（可选）", _redisPassword, "库号", _redisDatabase, 150));

        _sshPasswordRow = Row("跳板机口令", _sshPassword);
        var otpRow = Row("跳板机动态码", _sshOtp);
        otpRow.IsVisible = false;
        _sshMfa.IsCheckedChanged += (_, _) => otpRow.IsVisible = _sshMfa.IsChecked == true;
        _sshKeyRow = Group(
            PathRow("私钥文件", _sshKeyPath),
            Row("私钥口令（可选）", _sshPassphrase));
        _sshAuth.SelectionChanged += (_, _) => UpdateSshAuth();
        _sshFields = Group(
            Pair("跳板机", _sshHost, "端口", _sshPort, 110),
            Pair("用户名", _sshUser, "认证", _sshAuth, 130),
            _sshPasswordRow,
            _sshKeyRow,
            _sshMfa,
            otpRow);
        _sshFields.IsVisible = false;
        _useTunnel.IsCheckedChanged += (_, _) => _sshFields.IsVisible = _useTunnel.IsChecked == true;

        _tlsFields = Group(
            Row("模式", _tlsMode),
            PathRow("根证书", _rootCert),
            PathRow("客户端证书", _clientCert),
            PathRow("客户端私钥", _clientKey));
        _tlsFields.IsVisible = false;
        _useTls.IsCheckedChanged += (_, _) => _tlsFields.IsVisible = _useTls.IsChecked == true;

        _proxyFields = Group(
            Pair("类型", _proxyKind, "端口", _proxyPort, 110),
            Row("代理地址", _proxyHost),
            Pair("用户名（可选）", _proxyUser, "口令（可选）", _proxyPassword, 170));
        _proxyFields.IsVisible = false;
        _useProxy.IsCheckedChanged += (_, _) => _proxyFields.IsVisible = _useProxy.IsChecked == true;
        _proxyKind.SelectionChanged += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_proxyPort.Text) || _proxyPort.Text is "1080" or "8080")
            {
                _proxyPort.Text = _proxyKind.SelectedIndex == 0 ? "1080" : "8080";
            }
        };

        var transport = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                _useTunnel,
                _sshFields,
                _useTls,
                _tlsFields,
                _useProxy,
                _proxyFields,
            },
        };

        _error = new TextBlock { FontSize = 11, Foreground = Palette.Error, IsVisible = false };

        _transportExpander = new Expander
        {
            Header = new TextBlock { Text = "隧道、证书与代理（可选）", FontSize = 12 },
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = transport,
        };

        _providerBox.SelectionChanged += (_, _) =>
        {
            UpdateFields();
            UpdateTitle();
        };

        var connect = new Button { Content = submitText ?? "连接", IsDefault = true, MinWidth = 88 };
        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 88 };
        connect.Click += (_, _) =>
        {
            var profile = BuildProfile();
            if (profile is null)
            {
                return;
            }

            Close(profile);
        };
        cancel.Click += (_, _) => Close(null);

        Content = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = new Thickness(20),
                Spacing = 12,
                Children =
                {
                    Row("数据源类型", _providerBox),
                    Row("连接名", _name),
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 18,
                        Children = { _allowAgent, _readOnly },
                    },
                    Pair("连接超时", _connectTimeout, "命令超时", _commandTimeout, 150),
                    Row("时区", _timeZone),
                    _postgres,
                    _sqlite,
                    _redis,
                    _transportExpander,
                    _error,
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 8,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Margin = new Thickness(0, 8, 0, 0),
                        Children = { cancel, connect },
                    },
                },
            },
        };

        var remembered = last ?? _lastUsed;
        if (remembered is not null)
        {
            Prefill(remembered);
        }

        UpdateFields();
        UpdateTitle();
    }

    public static Task<ConnectionProfile?> ShowAsync(
        Window owner,
        IReadOnlyList<ProviderDescriptor> providers,
        string? defaultProvider,
        ConnectionProfile? last = null,
        IReadOnlyList<string>? existingNames = null,
        string? title = null,
        string? submitText = null)
        => new ConnectDialog(providers, defaultProvider, last, existingNames, title, submitText)
            .ShowDialog<ConnectionProfile?>(owner);

    private string ProviderId =>
        _providers.Count == 0 ? "postgres" : _providers[Math.Clamp(_providerBox.SelectedIndex, 0, _providers.Count - 1)].Id;

    private void UpdateFields()
    {
        var id = ProviderId;
        _postgres.IsVisible = id.Equals("postgres", StringComparison.OrdinalIgnoreCase);
        _sqlite.IsVisible = id.Equals("sqlite", StringComparison.OrdinalIgnoreCase);
        _redis.IsVisible = id.Equals("redis", StringComparison.OrdinalIgnoreCase);
        _error.IsVisible = false;
    }

    private void UpdateTitle()
    {
        Title = _dialogTitle + " · " + ProviderId;
    }

    /// <summary>按类型拼连接串；必填项空着就留在对话框里提示。</summary>
    private ConnectionProfile? BuildProfile()
    {
        var id = ProviderId;
        string connection;
        if (id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            if (Blank(_host.Text) || Blank(_database.Text) || Blank(_user.Text))
            {
                return Fail("主机、数据库、用户名都要填");
            }

            var port = ParsePort(_port.Text, 5432);
            connection = "Host=" + _host.Text!.Trim()
                         + ";Port=" + port
                         + ";Username=" + _user.Text!.Trim()
                         + ";Password=" + (_password.Text ?? string.Empty)
                         + ";Database=" + _database.Text!.Trim()
                         + ";Timeout=15";
        }
        else if (id.Equals("sqlite", StringComparison.OrdinalIgnoreCase))
        {
            if (Blank(_file.Text))
            {
                return Fail("选一个数据库文件");
            }

            connection = "Data Source=" + _file.Text!.Trim();
        }
        else
        {
            if (Blank(_redisHost.Text))
            {
                return Fail("填主机地址");
            }

            var port = ParsePort(_redisPort.Text, 6379);
            connection = _redisHost.Text!.Trim() + ":" + port;
            if (!Blank(_redisPassword.Text))
            {
                connection += ",password=" + _redisPassword.Text!.Trim();
            }

            if (!Blank(_redisDatabase.Text))
            {
                connection += ",defaultDatabase=" + ParsePort(_redisDatabase.Text, 0);
            }
        }

        _lastUsed = new ConnectionProfile(id, string.Empty, connection);
        var name = Blank(_name.Text)
            ? (_providers.FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? id)
            : _name.Text!.Trim();
        if (DuplicateMessage(name) is { } duplicate)
        {
            _name.Focus();
            _name.SelectAll();
            return Fail(duplicate);
        }
        var profile = new ConnectionProfile(id, name, connection, ReadOnly: _readOnly.IsChecked == true, Tls: ReadTls(), Proxy: ReadProxy(), AllowAgent: _allowAgent.IsChecked != false, ConnectTimeoutSeconds: TimeoutValue(_connectTimeout), CommandTimeoutSeconds: CommandTimeoutValue(), TimeZone: ConnectionTimeZone());
        if (_useTunnel.IsChecked == true)
        {
            if (Blank(_sshHost.Text))
            {
                return Fail("隧道缺少跳板机地址");
            }

            var keyAuth = _sshAuth.SelectedIndex == 1;
            if (keyAuth && Blank(_sshKeyPath.Text))
            {
                return Fail("私钥认证要选私钥文件");
            }

            if (!keyAuth && Blank(_sshPassword.Text))
            {
                return Fail("口令认证要填跳板机口令");
            }

            var mfa = _sshMfa.IsChecked == true;
            if (mfa && Blank(_sshOtp.Text))
            {
                return Fail("多因素认证要填动态验证码");
            }

            profile = profile with
            {
                Tunnel = new SshTunnelOptions(
                    _sshHost.Text!.Trim(),
                    ParsePort(_sshPort.Text, 22),
                    string.IsNullOrWhiteSpace(_sshUser.Text) ? null : _sshUser.Text.Trim(),
                    keyAuth ? null : _sshPassword.Text,
                    keyAuth ? _sshKeyPath.Text!.Trim() : null,
                    keyAuth && !Blank(_sshPassphrase.Text) ? _sshPassphrase.Text : null,
                    AcceptUnknownHostKey: false,
                    OneTimeCode: mfa ? _sshOtp.Text : null),
            };
        }

        return profile;
    }

    /// <summary>代理只保留类型、地址与账号，口令走凭据库。</summary>
    private ProxyOptions? ReadProxy()
    {
        if (_useProxy.IsChecked != true)
        {
            return null;
        }

        if (Blank(_proxyHost.Text))
        {
            return null;
        }

        return new ProxyOptions(
            _proxyKind.SelectedIndex == 1 ? ProxyKind.HttpConnect : ProxyKind.Socks5,
            _proxyHost.Text!.Trim(),
            ParsePort(_proxyPort.Text, _proxyKind.SelectedIndex == 1 ? 8080 : 1080),
            Blank(_proxyUser.Text) ? null : _proxyUser.Text!.Trim(),
            Blank(_proxyPassword.Text) ? null : _proxyPassword.Text);
    }

    private TlsOptions? ReadTls()
    {
        if (_useTls.IsChecked != true)
        {
            return null;
        }

        return new TlsOptions(
            _tlsMode.SelectedIndex switch
            {
                0 => TlsMode.Prefer,
                1 => TlsMode.Require,
                _ => TlsMode.VerifyFull,
            },
            Blank(_rootCert.Text) ? null : _rootCert.Text!.Trim(),
            Blank(_clientCert.Text) ? null : _clientCert.Text!.Trim(),
            Blank(_clientKey.Text) ? null : _clientKey.Text!.Trim());
    }

    private void UpdateSshAuth()
    {
        var keyAuth = _sshAuth.SelectedIndex == 1;
        _sshPasswordRow.IsVisible = !keyAuth;
        _sshKeyRow.IsVisible = keyAuth;
    }

    private ConnectionProfile? Fail(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
        return null;
    }

    /// <summary>最近一次连接的字段回填，省得每次重填。</summary>
    private void Prefill(ConnectionProfile profile)
    {
        for (var i = 0; i < _providers.Count; i++)
        {
            if (_providers[i].Id.Equals(profile.ProviderId, StringComparison.OrdinalIgnoreCase))
            {
                _providerBox.SelectedIndex = i;
                break;
            }
        }

        _name.Text = profile.Name;
        _allowAgent.IsChecked = profile.AllowAgent;
        _readOnly.IsChecked = profile.ReadOnly;
        _connectTimeout.SelectedIndex = profile.ConnectTimeoutSeconds switch
        {
            5 => 1,
            15 => 2,
            30 => 3,
            60 => 4,
            _ => 0,
        };
        _commandTimeout.SelectedIndex = profile.CommandTimeoutSeconds switch
        {
            30 => 1,
            60 => 2,
            300 => 3,
            0 => 4,
            _ => 0,
        };
        _timeZone.SelectedIndex = TimeZoneCatalog.Index(profile.TimeZone);
        PrefillTransport(profile);
        if (profile.ProviderId.Equals("sqlite", StringComparison.OrdinalIgnoreCase))
        {
            _file.Text = Value(profile.ConnectionString, "Data Source");
            return;
        }

        if (profile.ProviderId.Equals("redis", StringComparison.OrdinalIgnoreCase))
        {
            var parts = profile.ConnectionString.Split(',');
            var hostPort = parts[0].Split(':');
            _redisHost.Text = hostPort[0];
            _redisPort.Text = hostPort.Length > 1 ? hostPort[1] : "6379";
            foreach (var part in parts.Skip(1))
            {
                var pair = part.Split('=', 2);
                if (pair.Length == 2 && pair[0].Trim().Equals("password", StringComparison.OrdinalIgnoreCase))
                {
                    _redisPassword.Text = pair[1].Trim();
                }
                else if (pair.Length == 2 && pair[0].Trim().Equals("defaultDatabase", StringComparison.OrdinalIgnoreCase))
                {
                    _redisDatabase.Text = pair[1].Trim();
                }
            }

            return;
        }

        _host.Text = Value(profile.ConnectionString, "Host") ?? "localhost";
        _port.Text = Value(profile.ConnectionString, "Port") ?? "5432";
        _database.Text = Value(profile.ConnectionString, "Database") ?? "postgres";
        _user.Text = Value(profile.ConnectionString, "Username") ?? "postgres";
        _password.Text = Value(profile.ConnectionString, "Password") ?? string.Empty;
    }

    private void PrefillTransport(ConnectionProfile profile)
    {
        if (profile.Tunnel is { } tunnel)
        {
            _useTunnel.IsChecked = true;
            _sshHost.Text = tunnel.Host;
            _sshPort.Text = tunnel.Port.ToString();
            _sshUser.Text = tunnel.User ?? string.Empty;
            var keyAuth = !string.IsNullOrWhiteSpace(tunnel.PrivateKeyPath);
            _sshAuth.SelectedIndex = keyAuth ? 1 : 0;
            _sshPassword.Text = tunnel.Password ?? string.Empty;
            _sshKeyPath.Text = tunnel.PrivateKeyPath ?? string.Empty;
            _sshPassphrase.Text = tunnel.PrivateKeyPassphrase ?? string.Empty;
            _sshMfa.IsChecked = tunnel.OneTimeCode is { Length: > 0 };
            _sshOtp.Text = tunnel.OneTimeCode ?? string.Empty;
        }

        if (profile.Tls is { } tls)
        {
            _useTls.IsChecked = true;
            _tlsMode.SelectedIndex = tls.Mode switch
            {
                TlsMode.Prefer => 0,
                TlsMode.Require => 1,
                _ => 2,
            };
            _rootCert.Text = tls.RootCertificate ?? string.Empty;
            _clientCert.Text = tls.ClientCertificate ?? string.Empty;
            _clientKey.Text = tls.ClientKey ?? string.Empty;
        }

        if (profile.Proxy is { Kind: not ProxyKind.None } proxy)
        {
            _useProxy.IsChecked = true;
            _proxyKind.SelectedIndex = proxy.Kind == ProxyKind.Socks5 ? 0 : 1;
            _proxyHost.Text = proxy.Host;
            _proxyPort.Text = proxy.Port.ToString();
            _proxyUser.Text = proxy.User ?? string.Empty;
            _proxyPassword.Text = proxy.Password ?? string.Empty;
        }
    }

    private static ConnectionProfile? _lastUsed;

    /// <summary>自检用：展开隧道与证书分组。</summary>
    internal void ExpandTransport() => _transportExpander.IsExpanded = true;

    /// <summary>自检用：把三组开关都打开，检查字段排版。</summary>
    internal void EnableTransportGroups()
    {
        _transportExpander.IsExpanded = true;
        _useTunnel.IsChecked = true;
        _useTls.IsChecked = true;
        _useProxy.IsChecked = true;
    }

    private static string? Value(string connection, string key)
    {
        foreach (var part in connection.Split(';'))
        {
            var pair = part.Split('=', 2);
            if (pair.Length == 2 && pair[0].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                return pair[1].Trim();
            }
        }

        return null;
    }

    private static bool Blank(string? text) => string.IsNullOrWhiteSpace(text);

    private static int ParsePort(string? text, int fallback) =>
        int.TryParse(text?.Trim(), out var port) && port > 0 ? port : fallback;

    /// <summary>连接超时：0 号是“跟随设置”，其余按选项值；空表示不覆盖。</summary>
    private static int? TimeoutValue(ComboBox box) => box.SelectedIndex switch
    {
        1 => 5,
        2 => 15,
        3 => 30,
        4 => 60,
        _ => null,
    };

    /// <summary>命令超时：0 号跟随设置，4 号是显式不限（0），其余按秒。</summary>
    private int? CommandTimeoutValue() => _commandTimeout.SelectedIndex switch
    {
        1 => 30,
        2 => 60,
        3 => 300,
        4 => 0,
        _ => null,
    };

    /// <summary>同名连接不覆盖，提示换名；编辑旧连接时由调用方排除自身。</summary>
    internal string? DuplicateMessage(string name) =>
        _existingNames.Any(existing => existing.Equals(name, StringComparison.OrdinalIgnoreCase))
            ? "已有同名连接“" + name + "”，换个名字或先删除原连接"
            : null;

    /// <summary>跟随设置时返回空，打开会话后按全局默认时区显示。</summary>
    private string? ConnectionTimeZone()
    {
        var value = TimeZoneCatalog.Value(_timeZone.SelectedIndex);
        return value.Length == 0 ? null : value;
    }

    private static StackPanel Group(params Control[] children)
    {
        var panel = new StackPanel { Spacing = 10 };
        foreach (var child in children)
        {
            panel.Children.Add(child);
        }

        return panel;
    }

    private static Control Pair(string leftLabel, Control left, string rightLabel, Control right, double rightWidth)
    {
        var row = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,12," + rightWidth),
        };

        var first = Row(leftLabel, left);
        Avalonia.Controls.Grid.SetColumn(first, 0);
        row.Children.Add(first);

        var second = Row(rightLabel, right);
        Avalonia.Controls.Grid.SetColumn(second, 2);
        row.Children.Add(second);
        return row;
    }

    private static Control Row(string label, Control field)
    {
        field.HorizontalAlignment = HorizontalAlignment.Stretch;
        return new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new TextBlock { Text = label, FontSize = 12, Foreground = Palette.Muted },
                field,
            },
        };
    }

    /// <summary>文件路径一行：文本框加“浏览…”，选完回填绝对路径。</summary>
    private Control PathRow(string label, TextBox field)
    {
        var browse = new Button { Content = "浏览…", MinHeight = 0, Padding = new Thickness(10, 4) };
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
        field.Margin = new Thickness(0, 0, 6, 0);
        line.Children.Add(field);
        return Row(label, line);
    }
}


