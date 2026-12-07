using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>Advanced 分页：连接属性键值表（增删改）、VM options；顶部回显数据源 ID 与连接串预览。</summary>
internal sealed partial class ConnectDialog
{
    private readonly TextBox _advancedId = new() { IsReadOnly = true };
    private readonly TextBox _advancedConnection = new() { IsReadOnly = true, FontFamily = Palette.MonoFont, TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _advancedDriver = new() { IsReadOnly = true, Text = "未知" };
    private readonly StackPanel _propertyRows = new() { Spacing = 8 };
    private readonly TextBox _vmOptions = Multiline(string.Empty, "传递给驱动的虚拟机参数，一行一条；留空不附加。");

    private ScrollViewer BuildAdvancedPage() => Page(
        Section("连接信息"),
        Row("数据源 ID", _advancedId),
        Row("连接串", _advancedConnection),
        Row("驱动版本", _advancedDriver),
        Divider(),
        Section("连接属性"),
        BuildPropertiesTable(),
        Divider(),
        Section("高级选项"),
        Row("VM options", _vmOptions),
        Note("密码仅在勾选“保存密码”后写入本机凭据；未勾选时每次连接重新输入。"));

    private Control BuildPropertiesTable()
    {
        var add = new Button
        {
            Content = "添加属性",
            Height = 32,
            MinHeight = 32,
            Padding = new Thickness(12, 0),
        };
        add.Click += (_, _) => AddPropertyRow();

        var header = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,12,*,12,32"),
            Children =
            {
                new TextBlock { Text = "键", FontSize = 11, Foreground = Palette.Faint, VerticalAlignment = VerticalAlignment.Center },
                new TextBlock { Text = "值", FontSize = 11, Foreground = Palette.Faint, VerticalAlignment = VerticalAlignment.Center },
            },
        };
        Avalonia.Controls.Grid.SetColumn(header.Children[1], 2);

        var panel = new StackPanel { Spacing = 8, Children = { header, _propertyRows, add } };
        return panel;
    }

    private void AddPropertyRow(string? key = null, string? value = null)
    {
        var keyBox = new TextBox { Text = key ?? string.Empty, PlaceholderText = "属性键", HorizontalAlignment = HorizontalAlignment.Stretch };
        var valueBox = new TextBox { Text = value ?? string.Empty, PlaceholderText = "属性值", HorizontalAlignment = HorizontalAlignment.Stretch };
        var remove = new Button
        {
            Content = "−",
            Height = 32,
            MinHeight = 32,
            MinWidth = 32,
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Right,
        };

        var row = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,12,*,12,32"),
            Children = { keyBox, valueBox, remove },
            Tag = (keyBox, valueBox),
        };
        Avalonia.Controls.Grid.SetColumn(keyBox, 0);
        Avalonia.Controls.Grid.SetColumn(valueBox, 2);
        Avalonia.Controls.Grid.SetColumn(remove, 4);

        remove.Click += (_, _) =>
        {
            _propertyRows.Children.Remove(row);
        };

        _propertyRows.Children.Add(row);
    }

    private IReadOnlyDictionary<string, string> ReadProperties()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in _propertyRows.Children)
        {
            if (row is not Avalonia.Controls.Grid grid || grid.Tag is not (TextBox keyBox, TextBox valueBox))
            {
                continue;
            }

            var key = keyBox.Text?.Trim() ?? string.Empty;
            if (key.Length == 0)
            {
                continue;
            }

            result[key] = valueBox.Text?.Trim() ?? string.Empty;
        }

        return result.Count == 0 ? new Dictionary<string, string>() : result;
    }

    private void FillProperties(IReadOnlyDictionary<string, string>? properties)
    {
        _propertyRows.Children.Clear();
        if (properties is null)
        {
            return;
        }

        foreach (var (key, value) in properties)
        {
            AddPropertyRow(key, value);
        }
    }

    private void RefreshAdvanced()
    {
        // 预览不改变页脚已有的错误状态，避免翻到 Advanced 就抛出半截校验提示。
        var wasErrorVisible = _error.IsVisible;
        var errorText = _error.Text;
        var profile = BuildProfile();
        _error.IsVisible = wasErrorVisible;
        _error.Text = errorText;

        _advancedId.Text = profile?.ProviderId ?? ProviderId;
        _advancedConnection.Text = profile?.ConnectionString ?? string.Empty;
        _advancedDriver.Text = DriverInfo.Describe(ProviderId);
    }
}
