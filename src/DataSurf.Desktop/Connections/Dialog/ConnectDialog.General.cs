using Avalonia.Controls;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>General 分页：数据源类型、名称、服务器/文件/ Redis 连接信息、认证方式、JDBC URL、颜色与只读/生产标记。</summary>
internal sealed partial class ConnectDialog
{
    private static readonly string[] ColorTags = ["无", "蓝", "绿", "黄", "红", "紫"];
    private readonly ComboBox _colorBox = new() { ItemsSource = ColorTags, SelectedIndex = 0 };

    private static readonly string[] AuthMethods = ["用户名/密码", "Kerberos", "IAM"];
    private readonly ComboBox _authMethod = new() { ItemsSource = AuthMethods, SelectedIndex = 0 };
    private readonly TextBox _jdbcUrl = new() { PlaceholderText = "留空按主机/端口/库名拼装；填写后作为独立 JDBC URL 使用" };
    private readonly TextBlock _driverRow = new() { FontSize = 11, Foreground = Palette.Faint };

    private ScrollViewer BuildGeneralPage() => Page(
        Section("数据源"),
        Row("类型", _providerBox),
        Row("名称", _name),
        Divider(),
        _postgres,
        _sqlite,
        _redis,
        Section("认证"),
        Row("认证方式", _authMethod),
        Row("JDBC URL（可选）", _jdbcUrl),
        Divider(),
        Row("颜色", _colorBox),
        new StackPanel
        {
            Spacing = 8,
            Margin = new Avalonia.Thickness(0, 4, 0, 0),
            Children = { _readOnly, _production },
        },
        _driverRow);

    /// <summary>按当前 provider 刷新底部只读驱动行；版本读不到时显示「未知」。</summary>
    private void RefreshDriverRow()
    {
        _driverRow.Text = "驱动：" + DriverInfo.Describe(ProviderId);
        if (_schemaDriverVersion is not null)
        {
            _schemaDriverVersion.Text = DriverInfo.Describe(ProviderId);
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
}
