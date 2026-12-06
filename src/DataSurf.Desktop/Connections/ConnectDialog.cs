using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Connections;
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
    private readonly CheckBox _savePassword = new() { Content = "保存密码", FontSize = 12, IsChecked = true, HorizontalAlignment = HorizontalAlignment.Left, HorizontalContentAlignment = HorizontalAlignment.Left };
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
    private readonly ListBox _nav;
    private readonly ScrollViewer[] _pages;
    private IReadOnlyList<string>? _allSchemas;
    private readonly HashSet<string> _hiddenSchemas;
    private readonly Dictionary<string, CheckBox> _schemaChecks = new(StringComparer.OrdinalIgnoreCase);
    private readonly IReadOnlyList<string>? _databases;
    private readonly string? _currentDatabase;
    private readonly Func<string, Task<IReadOnlyList<string>>>? _schemaLoader;
    private readonly StackPanel _schemaListHost = new() { Spacing = 4 };
    private readonly TextBlock _schemaStatus = new() { FontSize = 11, Foreground = Palette.Faint, IsVisible = false };
    private ComboBox? _databaseChoice;

    public ConnectDialog(
        IReadOnlyList<ProviderDescriptor> providers,
        string? defaultProvider = null,
        ConnectionProfile? last = null,
        IReadOnlyList<string>? existingNames = null,
        string? title = null,
        string? submitText = null,
        IReadOnlyList<string>? schemas = null,
        IReadOnlyList<string>? hiddenSchemas = null,
        bool savePassword = true,
        IReadOnlyList<string>? databases = null,
        string? currentDatabase = null,
        Func<string, Task<IReadOnlyList<string>>>? schemaLoader = null)
    {
        _providers = providers;
        _existingNames = existingNames ?? Array.Empty<string>();
        _allSchemas = schemas;
        _databases = databases;
        _currentDatabase = currentDatabase;
        _schemaLoader = schemaLoader;
        _savePassword.IsChecked = savePassword;
        _hiddenSchemas = new HashSet<string>(hiddenSchemas ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        _dialogTitle = title ?? "连接到数据源";
        Title = _dialogTitle;
        Width = 820;
        Height = 610;
        MinWidth = 720;
        MinHeight = 500;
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
            Pair("用户名", _user, "密码", _password, 150),
            new Avalonia.Controls.Grid
            {
                ColumnDefinitions = new ColumnDefinitions("150,*"),
                Children = { _savePassword },
            });
        Avalonia.Controls.Grid.SetColumn(_savePassword, 1);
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

        _error = new TextBlock { FontSize = 11, Foreground = Palette.Error, IsVisible = false };

        var generalPage = Page(
            "常规",
            "连接地址和登录凭据。",
            Row("数据源类型", _providerBox),
            Row("名称", _name),
            Divider(),
            _postgres,
            _sqlite,
            _redis);

        var optionsPage = Page(
            "选项",
            "连接建立后使用的默认行为。",
            Pair("连接超时", _connectTimeout, "命令超时", _commandTimeout, 150),
            Row("时区", _timeZone),
            new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 18,
                Margin = new Thickness(0, 4, 0, 0),
                Children = { _readOnly, _allowAgent },
            });

        var securityPage = Page(
            "隧道与 TLS",
            "需要跳板机、证书或代理时在这里配置，不启用就保持默认。",
            Section("SSH 跳板机", _useTunnel, _sshFields),
            Divider(),
            Section("TLS", _useTls, _tlsFields),
            Divider(),
            Section("代理", _useProxy, _proxyFields));

        var schemasPage = Page(
            "架构",
            "选择结构树里要显示的模式；取消勾选只是隐藏，不会删除数据库对象。",
            BuildSchemaList());

        var advancedPage = Page(
            "高级",
            "数据源标识与只读信息。连接参数请在上面的字段中修改。",
            Row("数据源 ID", new TextBox
            {
                Text = ProviderId,
                IsReadOnly = true,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            }),
            Row("密码存储", new TextBlock
            {
                Text = "密码单独写入系统凭据库，不进入连接配置。",
                FontSize = 12,
                Foreground = Palette.Faint,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
            }));

        _pages = new[] { generalPage, optionsPage, securityPage, schemasPage, advancedPage };
        _nav = new ListBox
        {
            Width = 168,
            Background = Palette.SurfaceAlt,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6, 8),
            ItemsSource = new[]
            {
                new NavEntry("常规", "database"),
                new NavEntry("选项", "settings"),
                new NavEntry("隧道与 TLS", "lock"),
                new NavEntry("架构", "folder"),
                new NavEntry("高级", "terminal"),
            },
            ItemTemplate = new FuncDataTemplate<NavEntry>((entry, _) => new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    Icons.View(entry.Icon, 14, Palette.Muted),
                    new TextBlock
                    {
                        Text = entry.Title,
                        FontSize = 12,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            }, supportsRecycling: true),
            SelectedIndex = 0,
        };
        _nav.SelectionChanged += (_, _) => ShowPage();
        _nav.Styles.Add(new Style(x => x.OfType<ListBoxItem>())
        {
            Setters =
            {
                new Setter(ListBoxItem.MinHeightProperty, 30d),
                new Setter(ListBoxItem.PaddingProperty, new Thickness(10, 0)),
                new Setter(Avalonia.Controls.Primitives.TemplatedControl.FontSizeProperty, 12d),
            },
        });

        var pageHost = new Avalonia.Controls.Grid();
        for (var i = 0; i < _pages.Length; i++)
        {
            _pages[i].IsVisible = i == 0;
            pageHost.Children.Add(_pages[i]);
        }

        var body = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("168,*"),
        };
        Avalonia.Controls.Grid.SetColumn(_nav, 0);
        body.Children.Add(_nav);
        Avalonia.Controls.Grid.SetColumn(pageHost, 1);
        body.Children.Add(pageHost);

        var header = new Border
        {
            Padding = new Thickness(18, 12),
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new TextBlock
                    {
                        Text = "数据源属性",
                        FontSize = 15,
                        FontWeight = FontWeight.SemiBold,
                    },
                    new TextBlock
                    {
                        Text = "连接、凭据和网络设置",
                        FontSize = 11,
                        Foreground = Palette.Muted,
                    },
                },
            },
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

            Close(new ConnectionEditResult(profile, SelectedHiddenSchemas, _savePassword.IsChecked == true));
        };
        cancel.Click += (_, _) => Close(null);

        var footerPanel = new StackPanel { Spacing = 8 };
        footerPanel.Children.Add(_error);
        footerPanel.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { cancel, connect },
        });

        var footer = new Border
        {
            Padding = new Thickness(18, 10),
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = footerPanel,
        };

        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        root.Children.Add(body);
        Content = root;

        var remembered = last ?? _lastUsed;
        if (remembered is not null)
        {
            Prefill(remembered);
        }

        UpdateFields();
        UpdateTitle();
        _providerBox.SelectionChanged += (_, _) =>
        {
            UpdateFields();
            UpdateTitle();
        };
        _nav.SelectedIndex = 0;
    }

    private IReadOnlyList<string>? SelectedHiddenSchemas =>
        _allSchemas is null
            ? null
            : _allSchemas
                .Where(schema => !_schemaChecks.TryGetValue(schema, out var check) || check.IsChecked != true)
                .ToArray();

    private Control BuildSchemaList()
    {
        var panel = new StackPanel { Spacing = 8 };
        if (_databases is { Count: > 1 })
        {
            var database = new ComboBox
            {
                ItemsSource = _databases,
                SelectedItem = _currentDatabase ?? _databases[0],
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            _databaseChoice = database;
            database.SelectionChanged += async (_, _) =>
            {
                if (database.SelectedItem is not string selected || _schemaLoader is null)
                {
                    return;
                }

                _database.Text = selected;
                _schemaStatus.Text = "正在读取 " + selected + " 的模式…";
                _schemaStatus.IsVisible = true;
                try
                {
                    _allSchemas = await _schemaLoader(selected);
                    _schemaStatus.IsVisible = false;
                    RenderSchemas();
                }
                catch (Exception ex)
                {
                    _schemaStatus.Text = "读取模式失败：" + ex.Message;
                    _schemaStatus.IsVisible = true;
                }
            };
            panel.Children.Add(Row("数据库", database));
        }

        var selectAll = new Button
        {
            Content = "全选",
            Height = 26,
            MinHeight = 26,
            Padding = new Thickness(10, 0),
        };
        selectAll.Click += (_, _) =>
        {
            foreach (var check in _schemaChecks.Values)
            {
                check.IsChecked = true;
            }
        };
        var selectNone = new Button
        {
            Content = "全不选",
            Height = 26,
            MinHeight = 26,
            Padding = new Thickness(10, 0),
        };
        selectNone.Click += (_, _) =>
        {
            foreach (var check in _schemaChecks.Values)
            {
                check.IsChecked = false;
            }
        };
        panel.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { selectAll, selectNone },
        });
        panel.Children.Add(_schemaStatus);
        panel.Children.Add(_schemaListHost);
        RenderSchemas();
        return panel;
    }

    private void RenderSchemas()
    {
        _schemaChecks.Clear();
        _schemaListHost.Children.Clear();
        if (_allSchemas is null)
        {
            _schemaStatus.Text = "当前连接没有可读取的模式列表。保存后可在结构树里用“选择模式”调整。";
            _schemaStatus.IsVisible = true;
            return;
        }

        if (_allSchemas.Count == 0)
        {
            _schemaStatus.Text = "这个数据库没有模式。";
            _schemaStatus.IsVisible = true;
            return;
        }

        _schemaStatus.IsVisible = false;
        foreach (var schema in _allSchemas)
        {
            var check = new CheckBox
            {
                Content = schema,
                IsChecked = !_hiddenSchemas.Contains(schema),
                FontSize = 12,
                MinHeight = 26,
            };
            _schemaChecks[schema] = check;
            _schemaListHost.Children.Add(check);
        }
    }

    private void ShowPage()
    {
        var index = Math.Clamp(_nav.SelectedIndex, 0, _pages.Length - 1);
        for (var i = 0; i < _pages.Length; i++)
        {
            _pages[i].IsVisible = i == index;
        }
    }

    internal void SelectTabForDebug(int index) => _nav.SelectedIndex = index;

    internal void SelectDatabaseForDebug(string database) => _databaseChoice!.SelectedItem = database;

    public static Task<ConnectionEditResult?> ShowAsync(
        Window owner,
        IReadOnlyList<ProviderDescriptor> providers,
        string? defaultProvider,
        ConnectionProfile? last = null,
        IReadOnlyList<string>? existingNames = null,
        string? title = null,
        string? submitText = null,
        IReadOnlyList<string>? schemas = null,
        IReadOnlyList<string>? hiddenSchemas = null,
        bool savePassword = true,
        IReadOnlyList<string>? databases = null,
        string? currentDatabase = null,
        Func<string, Task<IReadOnlyList<string>>>? schemaLoader = null)
        => new ConnectDialog(providers, defaultProvider, last, existingNames, title, submitText, schemas, hiddenSchemas, savePassword, databases, currentDatabase, schemaLoader)
            .ShowDialog<ConnectionEditResult?>(owner);

    private string ProviderId =>
        _providers.Count == 0 ? "postgres" : _providers[Math.Clamp(_providerBox.SelectedIndex, 0, _providers.Count - 1)].Id;

    private void UpdateFields()
    {
        var id = ProviderId;
        var sql = IsServerBacked(id);
        _postgres.IsVisible = sql;
        _sqlite.IsVisible = id.Equals("sqlite", StringComparison.OrdinalIgnoreCase);
        _redis.IsVisible = id.Equals("redis", StringComparison.OrdinalIgnoreCase);
        _error.IsVisible = false;
        if (sql)
        {
            ApplyServerDefaults(id);
        }
    }

    /// <summary>主机/端口/库/用户/密码这一组三个服务端库共用，默认值按库切换。</summary>
    private static bool IsServerBacked(string id) =>
        id.Equals("postgres", StringComparison.OrdinalIgnoreCase)
        || id.Equals("mysql", StringComparison.OrdinalIgnoreCase)
        || id.Equals("sqlserver", StringComparison.OrdinalIgnoreCase);

    private static (string Port, string Database, string User) ServerDefaults(string id) =>
        id.ToLowerInvariant() switch
        {
            "mysql" => ("3306", "mysql", "root"),
            "sqlserver" => ("1433", "master", "sa"),
            _ => ("5432", "postgres", "postgres"),
        };

    /// <summary>只在字段还留着别的库的默认值时才改写，用户自己填过的内容不动。</summary>
    private void ApplyServerDefaults(string id)
    {
        var (port, database, user) = ServerDefaults(id);
        if (Blank(_port.Text) || _port.Text!.Trim() is "5432" or "3306" or "1433")
        {
            _port.Text = port;
        }

        if (Blank(_database.Text) || _database.Text!.Trim() is "postgres" or "mysql" or "master")
        {
            _database.Text = database;
        }

        if (Blank(_user.Text) || _user.Text!.Trim() is "postgres" or "root" or "sa")
        {
            _user.Text = user;
        }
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
        else if (id.Equals("mysql", StringComparison.OrdinalIgnoreCase))
        {
            if (Blank(_host.Text) || Blank(_database.Text) || Blank(_user.Text))
            {
                return Fail("主机、数据库、用户名都要填");
            }

            var port = ParsePort(_port.Text, 3306);
            connection = "Server=" + _host.Text!.Trim()
                         + ";Port=" + port
                         + ";Database=" + _database.Text!.Trim()
                         + ";User ID=" + _user.Text!.Trim()
                         + ";Password=" + (_password.Text ?? string.Empty)
                         + ";Connection Timeout=15";
        }
        else if (id.Equals("sqlserver", StringComparison.OrdinalIgnoreCase))
        {
            if (Blank(_host.Text) || Blank(_database.Text) || Blank(_user.Text))
            {
                return Fail("主机、数据库、用户名都要填");
            }

            var port = ParsePort(_port.Text, 1433);
            // SqlClient 7 默认强制加密且校验证书，本地自签实例会连不上；
            // 这里给兼容默认值，TLS 面板一启用就由 provider 覆盖。
            connection = "Server=" + _host.Text!.Trim() + "," + port
                         + ";Database=" + _database.Text!.Trim()
                         + ";User ID=" + _user.Text!.Trim()
                         + ";Password=" + (_password.Text ?? string.Empty)
                         + ";Encrypt=Optional;TrustServerCertificate=True;Connect Timeout=15";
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
        var profile = new ConnectionProfile(id, name, connection, ReadOnly: _readOnly.IsChecked == true, Tls: ReadTls(), Proxy: ReadProxy(), AllowAgent: _allowAgent.IsChecked != false, ConnectTimeoutSeconds: TimeoutValue(_connectTimeout), CommandTimeoutSeconds: CommandTimeoutValue(), TimeZone: ConnectionTimeZone(), SavePassword: _savePassword.IsChecked == true);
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

        if (profile.ProviderId.Equals("mysql", StringComparison.OrdinalIgnoreCase))
        {
            _host.Text = Value(profile.ConnectionString, "Server") ?? "localhost";
            _port.Text = Value(profile.ConnectionString, "Port") ?? "3306";
            _database.Text = Value(profile.ConnectionString, "Database") ?? "mysql";
            _user.Text = Value(profile.ConnectionString, "User ID") ?? Value(profile.ConnectionString, "UserID") ?? "root";
            _password.Text = Value(profile.ConnectionString, "Password") ?? string.Empty;
            return;
        }

        if (profile.ProviderId.Equals("sqlserver", StringComparison.OrdinalIgnoreCase))
        {
            var server = Value(profile.ConnectionString, "Server") ?? Value(profile.ConnectionString, "Data Source") ?? "localhost";
            var comma = server.IndexOf(',');
            _host.Text = comma > 0 ? server[..comma] : server;
            _port.Text = comma > 0 ? server[(comma + 1)..] : "1433";
            _database.Text = Value(profile.ConnectionString, "Database") ?? "master";
            _user.Text = Value(profile.ConnectionString, "User ID")
                         ?? Value(profile.ConnectionString, "UserID")
                         ?? Value(profile.ConnectionString, "User Id")
                         ?? "sa";
            _password.Text = Value(profile.ConnectionString, "Password") ?? string.Empty;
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

    /// <summary>自检用：切到指定分类页。</summary>
    internal void ShowPageForTest(int index) => _nav.SelectedIndex = Math.Clamp(index, 0, _pages.Length - 1);

    /// <summary>自检用：切到隧道与 TLS 页。</summary>
    internal void ExpandTransport() => _nav.SelectedIndex = 2;

    /// <summary>自检用：把三组开关都打开，检查字段排版。</summary>
    internal void EnableTransportGroups()
    {
        _nav.SelectedIndex = 2;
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

    private sealed record NavEntry(string Title, string Icon);

    internal sealed record ConnectionEditResult(
        ConnectionProfile Profile,
        IReadOnlyList<string>? HiddenSchemas,
        bool SavePassword = true);

    private static ScrollViewer Page(string title, string subtitle, params Control[] children)
    {
        var panel = new StackPanel
        {
            Margin = new Thickness(20, 16),
            Spacing = 14,
        };
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 15,
            FontWeight = FontWeight.SemiBold,
        });
        panel.Children.Add(new TextBlock
        {
            Text = subtitle,
            FontSize = 11,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
        });
        foreach (var child in children)
        {
            panel.Children.Add(child);
        }

        return new ScrollViewer
        {
            Content = panel,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };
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

    private static Border Divider() => new()
    {
        Height = 1,
        Background = Palette.Border,
        Margin = new Thickness(0, 2),
    };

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


