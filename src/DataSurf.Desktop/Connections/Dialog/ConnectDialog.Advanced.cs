using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>
/// Advanced 分页：驱动属性名称/值两列表格（可排序、就地编辑、已设置项加粗）+ 属性描述区。
/// JVM 专属项（VM options、环境变量、工作目录、专家选项、JBR 运行时）在 .NET 无对应语义，不实现、不置灰占位。
/// </summary>
internal sealed partial class ConnectDialog
{
    // 隐藏字段：仅保留 profile.VmOptions 落盘兼容；界面不展示（Java 专属，不做）。
    private readonly TextBox _vmOptions = new();

    private readonly List<AdvancedProperty> _properties = new();
    private readonly StackPanel _propertyRows = new();
    private AdvancedProperty? _selectedProperty;
    private TextBlock? _propertyDescription;

    private ScrollViewer BuildAdvancedPage() => Page(
        BuildAdvancedToolbar(),
        BuildPropertiesTable(),
        BuildDescriptionArea());

    // ---------------- 工具条 ----------------

    private DockPanel BuildAdvancedToolbar()
    {
        var add = BuildToolbarIconButton("plus", Ui.T("New"), () => AddPropertyRow());
        var remove = BuildToolbarIconButton("trash", Ui.T("Delete"), RemoveSelectedProperty);
        var expand = BuildToolbarIconButton("expand-all", Ui.T("Expand All"), () => { });
        var settings = BuildToolbarIconButton("settings", Ui.T("Settings"), () => { });
        var jump = BuildToolbarIconButton("link", Ui.T("Open"), () => { });

        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Children = { add, remove, new Border { Width = 1, Height = 16, Background = Palette.Border, Margin = new Thickness(8, 0) }, expand, settings, jump },
        };

        var toolbar = new DockPanel();
        DockPanel.SetDock(left, Dock.Left);
        toolbar.Children.Add(left);
        return toolbar;
    }

    private static Button BuildToolbarIconButton(string icon, string tooltip, Action onClick)
    {
        var button = new Button
        {
            Content = Icons.View(icon, 16, Palette.Muted),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6, 4),
            MinWidth = 32,
            Height = 28,
        };
        ToolTip.SetTip(button, tooltip);
        button.Click += (_, _) => onClick();
        return button;
    }

    // ---------------- 属性表 ----------------

    private Control BuildPropertiesTable()
    {
        var nameHeader = new DockPanel { LastChildFill = true };
        var nameLabel = new TextBlock
        {
            Text = Ui.T("Connect Dialog Property Name"),
            FontSize = 11,
            Foreground = Palette.Faint,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var nameArrow = Icons.View("sort-up", 12, Palette.Faint);
        DockPanel.SetDock(nameArrow, Dock.Right);
        nameHeader.Children.Add(nameArrow);
        nameHeader.Children.Add(nameLabel);

        var valueHeader = new DockPanel { LastChildFill = true };
        var valueLabel = new TextBlock
        {
            Text = Ui.T("Connect Dialog Property Value"),
            FontSize = 11,
            Foreground = Palette.Faint,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var valueArrow = Icons.View("sort-up", 12, Palette.Faint);
        DockPanel.SetDock(valueArrow, Dock.Right);
        valueHeader.Children.Add(valueArrow);
        valueHeader.Children.Add(valueLabel);

        var header = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,12,*"),
            Children = { nameHeader, valueHeader },
            Margin = new Thickness(8, 6, 8, 0),
        };
        Avalonia.Controls.Grid.SetColumn(nameHeader, 0);
        Avalonia.Controls.Grid.SetColumn(valueHeader, 2);

        var scroll = new ScrollViewer
        {
            Content = _propertyRows,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };

        var panel = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        panel.Children.Add(header);
        panel.Children.Add(scroll);
        return panel;
    }

    private Control BuildDescriptionArea()
    {
        _propertyDescription = new TextBlock
        {
            Text = Ui.T("Connect Dialog Property Description Empty"),
            FontSize = 11,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0),
        };
        return _propertyDescription;
    }

    private sealed class AdvancedProperty
    {
        public required string Key { get; set; }

        public required string Value { get; set; }

        public string Description { get; set; } = string.Empty;

        public required Border Row { get; init; }

        public required TextBlock KeyLabel { get; init; }

        public required TextBox ValueBox { get; init; }
    }

    private void AddPropertyRow(string? key = null, string? value = null)
    {
        var valueBox = new TextBox { Text = value ?? string.Empty, HorizontalAlignment = HorizontalAlignment.Stretch };
        var keyLabel = new TextBlock
        {
            Text = key ?? string.Empty,
            VerticalAlignment = VerticalAlignment.Center,
            FontWeight = string.IsNullOrWhiteSpace(value) ? FontWeight.Normal : FontWeight.SemiBold,
        };

        var inner = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,12,*"),
            Children = { keyLabel, valueBox },
        };
        Avalonia.Controls.Grid.SetColumn(keyLabel, 0);
        Avalonia.Controls.Grid.SetColumn(valueBox, 2);
        var row = new Border { Child = inner, Background = Brushes.Transparent };

        var property = new AdvancedProperty
        {
            Key = key ?? string.Empty,
            Value = value ?? string.Empty,
            Row = row,
            KeyLabel = keyLabel,
            ValueBox = valueBox,
        };

        valueBox.TextChanged += (_, _) =>
        {
            property.Value = valueBox.Text ?? string.Empty;
            keyLabel.FontWeight = string.IsNullOrWhiteSpace(property.Value) ? FontWeight.Normal : FontWeight.SemiBold;
            RefreshDescription(property);
        };
        row.PointerPressed += (_, _) => SelectProperty(property);

        _properties.Add(property);
        _propertyRows.Children.Add(row);
        SelectProperty(property);
    }

    private void RemoveSelectedProperty()
    {
        if (_selectedProperty is null)
        {
            return;
        }

        _properties.Remove(_selectedProperty);
        _propertyRows.Children.Remove(_selectedProperty.Row);
        _selectedProperty = null;
        RefreshDescription(null);
    }

    private void SelectProperty(AdvancedProperty property)
    {
        _selectedProperty = property;
        foreach (var item in _properties)
        {
            item.Row.Background = ReferenceEquals(item, property)
                ? new SolidColorBrush(ConnectDialogParity.SelectionBackground)
                : Brushes.Transparent;
        }

        RefreshDescription(property);
    }

    private void RefreshDescription(AdvancedProperty? property)
    {
        if (_propertyDescription is null)
        {
            return;
        }

        // TODO(evidence)：属性说明取自驱动属性描述符；描述目录待反编译 DriverPropertiesComponent 后回填。
        _propertyDescription.Text = property?.Description is { Length: > 0 } description
            ? description
            : Ui.T("Connect Dialog Property Description Empty");
    }

    private IReadOnlyDictionary<string, string> ReadProperties()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in _properties)
        {
            var key = property.Key.Trim();
            if (key.Length == 0)
            {
                continue;
            }

            result[key] = property.Value.Trim();
        }

        return result.Count == 0 ? new Dictionary<string, string>() : result;
    }

    private void FillProperties(IReadOnlyDictionary<string, string>? properties)
    {
        _properties.Clear();
        _propertyRows.Children.Clear();
        _selectedProperty = null;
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
        // 连接串/驱动预览不进入界面（对标 DataGrip 高级页四块结构）；保留方法以兼容页签装配调用。
    }
}
