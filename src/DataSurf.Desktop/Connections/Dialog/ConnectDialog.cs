using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Connections.Dialog;
/// <summary>
/// 连接对话框：左侧是数据源草稿列表，右侧按分页给字段；用户只填主机、端口、库名这类值，
/// 连接串由对话框拼，不要求手写分号串。
/// </summary>
internal sealed partial class ConnectDialog : Window
{
    private readonly IReadOnlyList<ProviderDescriptor> _providers;
    private readonly IReadOnlyList<string> _existingNames;
    private readonly string _dialogTitle;
    private readonly ComboBox _providerBox;
    private readonly TextBox _name;
    private readonly CheckBox _allowAgent = new() { Content = "允许智能体访问", FontSize = 12, IsChecked = true };
    private readonly CheckBox _readOnly = new() { Content = "只读连接", FontSize = 12 };
    private readonly CheckBox _production = new() { Content = "生产环境", FontSize = 12 };
    private readonly CheckBox _optionsReadOnly;
    private readonly CheckBox _autocommit;
    private readonly TextBox _defaultSchema = new() { PlaceholderText = "留空跟随服务器默认", HorizontalAlignment = HorizontalAlignment.Stretch };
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
    private readonly ComboBox _database = new()
    {
        IsEditable = true,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        Text = "postgres",
    };
    private readonly TextBox _user = new() { Text = "postgres" };
    private readonly TextBox _password = new() { PasswordChar = '•' };
    private readonly ComboBox _saveStorage = new()
    {
        ItemsSource = new[] { Ui.T("Connect Dialog Storage Permanent"), Ui.T("Connect Dialog Storage Session") },
        SelectedIndex = 0,
        HorizontalAlignment = HorizontalAlignment.Left,
        Width = ConnectDialogParity.SecondFieldWidth,
    };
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
    private readonly PageTabStrip _nav;
    private readonly Control[] _pages;
    private Control? _connectionTypeSwitch;
    private int _connectionTypeIndex;
    private readonly Button _applyButton;
    private bool _dirty;

    private readonly List<DataSourceDraft> _drafts;
    private DataSourceDraft? _selectedDraft;
    private readonly HashSet<string> _deletedNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly Func<ConnectionProfile, Task<IDbSession>>? _openSession;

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
        : this(
            providers,
            defaultProvider,
            last,
            existingNames,
            title,
            submitText,
            schemas,
            hiddenSchemas,
            savePassword,
            databases,
            currentDatabase,
            schemaLoader,
            null,
            null)
    {
    }

    /// <summary>完整构造：额外接收初始草稿列表与会话打开委托；缺省委托退回组合根宿主。</summary>
    public ConnectDialog(
        IReadOnlyList<ProviderDescriptor> providers,
        string? defaultProvider,
        ConnectionProfile? last,
        IReadOnlyList<string>? existingNames,
        string? title,
        string? submitText,
        IReadOnlyList<string>? schemas,
        IReadOnlyList<string>? hiddenSchemas,
        bool savePassword,
        IReadOnlyList<string>? databases,
        string? currentDatabase,
        Func<string, Task<IReadOnlyList<string>>>? schemaLoader,
        IReadOnlyList<ConnectionProfile>? initialDrafts,
        Func<ConnectionProfile, Task<IDbSession>>? openSession)
    {
        _providers = providers;
        _existingNames = existingNames ?? Array.Empty<string>();
        _initialSchemas = schemas;
        _databases = databases;
        _currentDatabase = currentDatabase;
        _schemaLoader = schemaLoader;
        _database.ItemsSource = _databases is { Count: > 0 } ? _databases : Array.Empty<string>();
        _saveStorage.SelectedIndex = savePassword ? 0 : 1;
        _hiddenSchemas = new HashSet<string>(hiddenSchemas ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        _dialogTitle = title ?? "连接到数据源";
        _openSession = openSession ?? (App.Host is { } host
            ? new Func<ConnectionProfile, Task<IDbSession>>(profile => host.OpenAsync(profile, CancellationToken.None))
            : null);
        Title = _dialogTitle;
        // 对比画布尺寸 996×639（PR 并排对比图口径）；源码侧窗口尺寸无常量。
        Width = 996;
        Height = 639;
        MinWidth = 996;
        MinHeight = 639;
        CanResize = true;
        Background = Palette.Surface;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.None };
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _optionsReadOnly = new CheckBox { Content = "只读会话", FontSize = 12 };
        _autocommit = new CheckBox { Content = "自动提交", FontSize = 12, IsChecked = true, IsEnabled = false };
        ToolTip.SetTip(_autocommit, "本版本按 provider 默认事务行为执行，不提供自动提交开关");
        _readOnly.IsCheckedChanged += (_, _) => _optionsReadOnly.IsChecked = _readOnly.IsChecked;
        _optionsReadOnly.IsCheckedChanged += (_, _) => _readOnly.IsChecked = _optionsReadOnly.IsChecked;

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
                    ProviderBrand.View(provider.Id, 16),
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
        _connectionTypeSwitch = BuildSegmented(
            [Ui.T("Connect Connection Type Default"), Ui.T("Connect Connection Type Url Only")],
            0,
            index =>
            {
                _connectionTypeIndex = index;
                UpdateConnectionTypeVisibility();
                MarkDirty();
            });
        _saveStorage.SelectionChanged += (_, _) => MarkDirty();

        _postgres = Group(Pair(Ui.T("Host"), _host, Ui.T("Port"), _port, ConnectDialogParity.SecondFieldWidth));
        _sqlite = Group(Row(Ui.T("Database File"), _file));
        _redis = Group(
            Pair(Ui.T("Host"), _redisHost, Ui.T("Port"), _redisPort, ConnectDialogParity.SecondFieldWidth),
            Pair(Ui.T("Password (optional)"), _redisPassword, Ui.T("Database Number"), _redisDatabase, ConnectDialogParity.SecondFieldWidth));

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
            PathRow("信任库", _trustStore),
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

        _drafts = new List<DataSourceDraft>();
        if (initialDrafts is { Count: > 0 })
        {
            _drafts.AddRange(initialDrafts.Select(profile => new DataSourceDraft { Id = NewDraftId(), Profile = profile }));
        }
        else if (last is { } rememberedProfile)
        {
            _drafts.Add(new DataSourceDraft { Id = NewDraftId(), Profile = rememberedProfile });
        }
        else
        {
            _drafts.Add(BlankDraft());
        }

        var generalPage = BuildGeneralPage();
        var optionsPage = BuildOptionsPage();
        var securityPage = BuildSecurityPage();
        var schemasPage = BuildSchemasPage();
        var advancedPage = BuildAdvancedPage();

        _pages = new[] { generalPage, optionsPage, securityPage, schemasPage, advancedPage };
        _nav = new PageTabStrip(
            new[]
            {
                Ui.T("General"),
                Ui.T("Options"),
                Ui.T("SSH/SSL"),
                Ui.T("Schemas"),
                Ui.T("Advanced"),
            },
            new[] { "database", "settings", "lock", "folder", "terminal" });
        _nav.SelectionChanged += (_, _) => ShowPage();
        _nav.Select(0);

        var pageHost = new Avalonia.Controls.Grid();
        for (var i = 0; i < _pages.Length; i++)
        {
            _pages[i].IsVisible = i == 0;
            pageHost.Children.Add(_pages[i]);
        }

        var templateLink = new Button
        {
            Content = Ui.T("Schemas Save as Template"),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = Palette.Accent,
            Padding = new Thickness(12, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _schemaTemplateHint = new TextBlock
        {
            FontSize = 11,
            Foreground = Palette.Faint,
            IsVisible = false,
            Margin = new Thickness(12, 0),
        };
        templateLink.Click += (_, _) =>
        {
            _schemaTemplateHint!.Text = Ui.T("Schemas Template Unavailable");
            _schemaTemplateHint!.IsVisible = true;
        };

        // 顶部行：名称输入框 + 颜色下拉 + 添加注释链接，同一行（对标参考图顶部）。
        var nameLabel = new TextBlock
        {
            Text = Ui.T("Name"),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Foreground = Palette.Muted,
            Margin = new Thickness(0, 0, 8, 0),
        };
        var nameHost = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(nameLabel, Dock.Left);
        nameHost.Children.Add(nameLabel);
        nameHost.Children.Add(_name);

        // TODO(evidence)：注释落盘字段后端尚未提供，链接先占位，待对照表与后端确认后接入。
        var commentLink = new Button
        {
            Content = Ui.T("Connect Dialog Add Comment"),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = Palette.Accent,
            Padding = new Thickness(12, 0),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
        };

        var topRow = new DockPanel { Margin = new Thickness(16, 12, 16, 8) };
        DockPanel.SetDock(commentLink, Dock.Right);
        DockPanel.SetDock(_colorBox, Dock.Right);
        topRow.Children.Add(commentLink);
        topRow.Children.Add(_colorBox);
        topRow.Children.Add(nameHost);

        var navPanel = new DockPanel();
        DockPanel.SetDock(templateLink, Dock.Right);
        navPanel.Children.Add(_nav);
        navPanel.Children.Add(templateLink);
        var navHost = new StackPanel { Children = { navPanel, _schemaTemplateHint } };
        DockPanel.SetDock(navHost, Dock.Top);

        var rightPane = new DockPanel();
        DockPanel.SetDock(topRow, Dock.Top);
        rightPane.Children.Add(topRow);
        DockPanel.SetDock(navHost, Dock.Top);
        rightPane.Children.Add(navHost);
        rightPane.Children.Add(pageHost);

        // 左栏：图标栏 45 + 列表 248（截图量测，对照表附录 D）；右栏自适应。
        var body = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions(ConnectDialogParity.LeftPaneWidth + ",*"),
        };
        var leftAssembly = BuildLeftAssembly();
        Avalonia.Controls.Grid.SetColumn(leftAssembly, 0);
        body.Children.Add(leftAssembly);
        Avalonia.Controls.Grid.SetColumn(rightPane, 1);
        body.Children.Add(rightPane);

        var ok = new Button { Content = Ui.T("OK"), IsDefault = true, MinWidth = 88, Height = 32, MinHeight = 32, Padding = new Thickness(12, 0) };
        var cancel = new Button { Content = Ui.T("Cancel"), IsCancel = true, MinWidth = 88, Height = 32, MinHeight = 32, Padding = new Thickness(12, 0) };
        _applyButton = new Button { Content = Ui.T("Apply"), MinWidth = 88, Height = 32, MinHeight = 32, Padding = new Thickness(12, 0), IsEnabled = false };
        ok.Click += (_, _) =>
        {
            var profile = BuildProfile();
            if (profile is null)
            {
                return;
            }

            if (_selectedDraft is not null)
            {
                _selectedDraft.Profile = profile;
            }

            Close(new ConnectionEditResult(
                profile,
                SelectedHiddenSchemas,
                _saveStorage.SelectedIndex == 0,
                DraftSnapshots(),
                DeletedNames));
        };
        cancel.Click += (_, _) => Close(null);
        _applyButton.Click += (_, _) =>
        {
            CaptureCurrent();
            _dirty = false;
            RefreshApplyState();
        };

        var footerPanel = new StackPanel { Spacing = 8 };
        footerPanel.Children.Add(_error);
        footerPanel.Children.Add(new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Children = { ok, cancel, _applyButton },
        });

        var footer = new Border
        {
            Padding = new Thickness(16, 12),
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = footerPanel,
        };

        var testPanel = BuildTestConnectionPanel();
        DockPanel.SetDock(testPanel, Dock.Bottom);

        var root = new DockPanel();
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        root.Children.Add(testPanel);
        root.Children.Add(body);
        Content = root;

        _selectedDraft = _drafts[0];
        var remembered = last ?? _lastUsed;
        if (remembered is not null)
        {
            Prefill(remembered);
        }

        UpdateFields();
        UpdateTitle();
        RenderDraftList();
        _colorBox.SelectionChanged += (_, _) => ApplyColorTagToDraft();
        SyncColorTag();
        WireDirty(_name, _host, _port, _user, _password, _redisHost, _redisPort, _redisPassword, _redisDatabase, _file);
        _database.SelectionChanged += (_, _) => MarkDirty();
        _database.LostFocus += (_, _) => MarkDirty();
        _providerBox.SelectionChanged += (_, _) =>
        {
            UpdateFields();
            UpdateTitle();
            RefreshDriverRow();
            RefreshAdvanced();
            MarkDirty();
        };
        _authMethod.SelectionChanged += (_, _) => MarkDirty();
        _nav.Select(0);
        RefreshDriverRow();
        _dirty = false;
        RefreshApplyState();
    }

    private void CaptureCurrent()
    {
        if (_selectedDraft is null)
        {
            return;
        }

        var profile = BuildProfile();
        if (profile is not null)
        {
            _selectedDraft.Profile = profile;
            _selectedDraft.IsNew = false;
        }
    }

    private void MarkDirty()
    {
        _dirty = true;
        RefreshApplyState();
    }

    private void RefreshApplyState() => _applyButton.IsEnabled = _dirty;

    private void WireDirty(params TextBox[] fields)
    {
        foreach (var field in fields)
        {
            field.TextChanged += (_, _) => MarkDirty();
        }
    }

    /// <summary>连接类型为「仅 URL」时隐藏服务器分组，只保留多行 URL；默认类型按 provider 显示。</summary>
    private void UpdateConnectionTypeVisibility()
    {
        var urlOnly = _connectionTypeIndex == 1;
        _postgres.IsVisible = !urlOnly && IsServerBacked(ProviderId);
        _sqlite.IsVisible = !urlOnly && ProviderId.Equals("sqlite", StringComparison.OrdinalIgnoreCase);
        _redis.IsVisible = !urlOnly && ProviderId.Equals("redis", StringComparison.OrdinalIgnoreCase);
    }

    private IReadOnlyList<ConnectionProfile> DraftSnapshots() =>
        _drafts.Select(draft => draft.Profile).ToArray();

    private IReadOnlyList<string> DeletedNames => _deletedNames.ToArray();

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
        UpdateConnectionTypeVisibility();
        _error.IsVisible = false;
        if (IsServerBacked(id))
        {
            ApplyServerDefaults(id);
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

        var connectionString = string.IsNullOrWhiteSpace(_jdbcUrl.Text) ? connection : _jdbcUrl.Text!.Trim();
        var profile = new ConnectionProfile(
            id,
            name,
            connectionString,
            ReadOnly: _readOnly.IsChecked == true,
            Environment: _production.IsChecked == true ? "生产" : null,
            Tls: ReadTls(),
            Proxy: ReadProxy(),
            AllowAgent: _allowAgent.IsChecked != false,
            ConnectTimeoutSeconds: TimeoutValue(_connectTimeout),
            CommandTimeoutSeconds: CommandTimeoutValue(),
            TimeZone: ConnectionTimeZone(),
            SavePassword: _saveStorage.SelectedIndex == 0,
            AuthMethod: AuthMethodValue(_authMethod.SelectedIndex),
            JdbcUrl: Blank(_jdbcUrl.Text) ? null : _jdbcUrl.Text!.Trim(),
            StartupScript: Blank(_startupScript.Text) ? null : _startupScript.Text!.Trim(),
            IntrospectionScope: IntrospectionValue(_introspection.SelectedIndex),
            IdleDisconnectSeconds: IdleDisconnectValue(_idleDisconnect.SelectedIndex),
            TrustStore: ReadTls()?.TrustStore,
            Properties: ReadProperties(),
            VmOptions: Blank(_vmOptions.Text) ? null : _vmOptions.Text!.Trim(),
            SchemasPattern: Blank(_schemasPattern.Text) ? null : _schemasPattern.Text!.Trim(),
            ObjectFilter: Blank(_objectFilter.Text) ? null : _objectFilter.Text!.Trim());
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
        _production.IsChecked = DataSourceBadges.IsProduction(profile);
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
        _authMethod.SelectedIndex = AuthMethodIndex(profile.AuthMethod);
        _jdbcUrl.Text = profile.JdbcUrl ?? string.Empty;
        _startupScript.Text = profile.StartupScript ?? string.Empty;
        _introspection.SelectedIndex = IntrospectionIndex(profile.IntrospectionScope);
        _idleDisconnect.SelectedIndex = IdleDisconnectIndex(profile.IdleDisconnectSeconds);
        FillProperties(profile.Properties);
        _vmOptions.Text = profile.VmOptions ?? string.Empty;
        _schemasPattern.Text = profile.SchemasPattern ?? "0:0";
        _objectFilter.Text = profile.ObjectFilter ?? string.Empty;
        RefreshDriverRow();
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

    private static ConnectionProfile? _lastUsed;

    internal sealed record ConnectionEditResult(
        ConnectionProfile Profile,
        IReadOnlyList<string>? HiddenSchemas,
        bool SavePassword = true,
        IReadOnlyList<ConnectionProfile>? Drafts = null,
        IReadOnlyList<string>? DeletedNames = null);
}
