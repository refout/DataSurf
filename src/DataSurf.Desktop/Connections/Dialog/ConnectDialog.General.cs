using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using DataSurf.Core.Connections;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>
/// 常规分页：驱动下拉（图标 + 锁标记）、连接类型、服务器连接信息、身份验证、用户、
/// 密码 + 保存同排、数据库、多行 JDBC URL；颜色选择在顶部行。
/// </summary>
internal sealed partial class ConnectDialog
{
    private static readonly string[] ColorTags = ["无", "蓝", "绿", "黄", "红", "紫"];
    private readonly ComboBox _colorBox = new() { ItemsSource = ColorTags, SelectedIndex = 0 };
    private readonly TextBox _comment = new()
    {
        PlaceholderText = Ui.T("Connect Dialog Comment Empty"),
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
    };
    private readonly StackPanel _commentRow = new() { IsVisible = false, Spacing = 4 };
    private readonly TextBlock _storageNotice = new()
    {
        IsVisible = false,
        FontSize = 11,
        Foreground = Palette.Warning,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 4, 0, 0),
    };

    private static string[] AuthMethods => [Ui.T("Connect Dialog Auth Password"), "Kerberos", "IAM"];
    private readonly ComboBox _authMethod = new() { ItemsSource = AuthMethods, SelectedIndex = 0 };
    private readonly TextBox _jdbcUrl = UrlField(string.Empty, string.Empty);
    private readonly TextBlock _driverRow = new() { FontSize = 11, Foreground = Palette.Faint };
    private Control? _authRow;
    private Control? _userRow;
    private Control? _passwordRow;
    private Control? _databaseRow;
    private Control? _jdbcRow;
    private Control? _rewriteNote;

    private ScrollViewer BuildGeneralPage()
    {
        _authRow = Row(Ui.T("Connect Dialog Authentication"), _authMethod);
        _userRow = Row(Ui.T("Username"), _user);
        _passwordRow = Pair(Ui.T("Password"), _password, null, _saveStorage, ConnectDialogParity.SecondFieldWidth);
        _databaseRow = Row(Ui.T("Database"), _database);
        _jdbcRow = UrlRow(_jdbcUrl);
        _rewriteNote = Note(Ui.T("Connect Dialog Rewrite Above"));

        return Page(
            Row(Ui.T("Type"), ProviderRowWithLock()),
            Row(Ui.T("Connect Dialog Connection Type"), _connectionTypeSwitch!),
            _postgres,
            _sqlite,
            _redis,
            _authRow!,
            _userRow!,
            _passwordRow!,
            _storageNotice,
            _databaseRow!,
            _jdbcRow!,
            _rewriteNote!,
            _driverRow);
    }

    /// <summary>驱动下拉：左侧品牌图标（下拉模板内），右侧锁标记（对照表 §8 locked.svg）。</summary>
    private Control ProviderRowWithLock()
    {
        var lockIcon = Icons.View("lock", 16, Palette.Muted);
        var host = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(lockIcon, Dock.Right);
        host.Children.Add(lockIcon);
        host.Children.Add(_providerBox);
        return host;
    }

    /// <summary>按当前 provider 刷新底部只读驱动行；版本读不到时只显示驱动名，不伪造版本号。</summary>
    private void RefreshDriverRow()
    {
        _driverRow.Text = Ui.T("Connect Dialog Driver Prefix") + DriverInfo.Describe(ProviderId);
        if (_testDriverVersion is not null)
        {
            _testDriverVersion.Text = DriverInfo.Describe(ProviderId);
        }
    }

    private void SyncColorTag()
    {
        var tag = _selectedDraft?.ColorTag;
        _colorBox.SelectedItem = string.IsNullOrWhiteSpace(tag) ? ColorTags[0] : tag;
    }

    private void ApplyColorTagToDraft()
    {
        if (_selectedDraft is not null && _colorBox.SelectedItem is string tag)
        {
            _selectedDraft.ColorTag = tag.Equals(ColorTags[0], StringComparison.Ordinal) ? null : tag;
        }
    }

    /// <summary>展开注释行（对标 DataGrip「添加注释」链接点击后显示 myComment 行）并聚焦输入框。</summary>
    private void ShowCommentRow()
    {
        _commentRow.IsVisible = true;
        _comment.Focus();
    }

    /// <summary>按已保存配置回填注释；有值时保持注释行展开，无值时收起。</summary>
    private void SyncComment(string? comment)
    {
        _comment.Text = comment ?? string.Empty;
        _commentRow.IsVisible = !Blank(comment);
    }

    private static string AuthMethodValue(int index) => index switch
    {
        1 => "kerberos",
        2 => "iam",
        _ => "password",
    };

    private static int AuthMethodIndex(string? method) => method?.ToLowerInvariant() switch
    {
        "kerberos" => 1,
        "iam" => 2,
        _ => 0,
    };

    /// <summary>平台凭据存储不可用时，强制本次会话保存并在密码行下方明示原因；不回落明文保存。</summary>
    private void ApplySecretStoreAvailability()
    {
        var store = ConnectionStore.Default.SecretStore;
        if (!store.IsAvailable)
        {
            if (!IsServerBacked(ProviderId))
            {
                return;
            }

            _saveStorage.SelectedIndex = 1;
            _saveStorage.IsEnabled = false;
            _storageNotice.Text = Ui.T("Connect Dialog Storage Unavailable Notice") + " " + ReasonText(store.UnavailableReason);
            _storageNotice.IsVisible = true;
        }
    }

    private static string ReasonText(string? reason) => reason switch
    {
        "no-dbus-session" => Ui.T("Connect Dialog Storage Unavailable Reason NoDbus"),
        "secret-service-unavailable" => Ui.T("Connect Dialog Storage Unavailable Reason SecretService"),
        _ => Ui.T("Connect Dialog Storage Unavailable Reason Platform"),
    };
}
