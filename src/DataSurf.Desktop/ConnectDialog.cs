using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;

namespace DataSurf.Desktop;

/// <summary>
/// 连接对话框：按数据源类型给字段，用户只填主机、端口、库名这类值，
/// 连接串由对话框拼，不要求手写分号串。
/// </summary>
internal sealed class ConnectDialog : Window
{
    private readonly IReadOnlyList<ProviderDescriptor> _providers;
    private readonly ComboBox _providerBox;
    private readonly TextBox _name;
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

    public ConnectDialog(
        IReadOnlyList<ProviderDescriptor> providers,
        string? defaultProvider = null,
        ConnectionProfile? last = null)
    {
        _providers = providers;
        Title = "连接到数据源";
        Width = 560;
        Height = 410;
        CanResize = false;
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

        _error = new TextBlock { FontSize = 11, Foreground = Palette.Error, IsVisible = false };

        _providerBox.SelectionChanged += (_, _) =>
        {
            UpdateFields();
            UpdateTitle();
        };

        var connect = new Button { Content = "连接", IsDefault = true, MinWidth = 88 };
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

        Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 12,
            Children =
            {
                Row("数据源类型", _providerBox),
                Row("连接名", _name),
                _postgres,
                _sqlite,
                _redis,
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
        ConnectionProfile? last = null)
        => new ConnectDialog(providers, defaultProvider, last).ShowDialog<ConnectionProfile?>(owner);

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
        Title = "连接到数据源 · " + ProviderId;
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
        return new ConnectionProfile(id, name, connection);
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

    private static ConnectionProfile? _lastUsed;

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
}
