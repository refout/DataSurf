using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Connections;
using DataSurf.Core.Connections.Metadata;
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
    private int _sortColumn;
    private bool _sortDescending;

    private Control BuildAdvancedPage()
    {
        var panel = new DockPanel { Margin = new Thickness(16) };
        var toolbar = BuildAdvancedToolbar();
        DockPanel.SetDock(toolbar, Dock.Top);
        panel.Children.Add(toolbar);
        panel.Children.Add(BuildPropertiesTable());
        return panel;
    }

    // ---------------- 工具条 ----------------

    private DockPanel BuildAdvancedToolbar()
    {
        var add = BuildToolbarIconButton("plus", Ui.T("New"), () => AddPropertyRow());
        var remove = BuildToolbarIconButton("minus", Ui.T("Delete"), RemoveSelectedProperty);

        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Children = { add, remove },
        };

        var toolbar = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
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
        var nameHeader = BuildHeader(Ui.T("Connect Dialog Property Name"), 0);
        var valueHeader = BuildHeader(Ui.T("Connect Dialog Property Value"), 1);

        var header = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            ColumnSpacing = 12,
            Margin = new Thickness(8, 6, 8, 0),
            Children = { nameHeader, valueHeader },
        };
        Avalonia.Controls.Grid.SetColumn(nameHeader, 0);
        Avalonia.Controls.Grid.SetColumn(valueHeader, 1);

        _propertyDescription = new TextBlock
        {
            Text = string.Empty,
            FontSize = 11,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.NoWrap,
            MaxWidth = 655,
            TextTrimming = TextTrimming.WordEllipsis,
            Height = 48,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(8, 8, 8, 0),
        };

        var scroll = new ScrollViewer
        {
            Content = _propertyRows,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        };

        var panel = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(_propertyDescription, Dock.Bottom);
        panel.Children.Add(header);
        panel.Children.Add(_propertyDescription);
        panel.Children.Add(scroll);
        return panel;
    }

    private Control BuildHeader(string label, int column)
    {
        var active = _sortColumn == column;
        var arrow = Icons.View(
            active && _sortDescending ? "sort-down" : "sort-up",
            12,
            active ? Palette.Text : Palette.Faint);
        var block = new TextBlock
        {
            Text = label,
            FontSize = 11,
            Foreground = Palette.Faint,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var dock = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(arrow, Dock.Right);
        dock.Children.Add(arrow);
        dock.Children.Add(block);
        dock.PointerPressed += (_, _) => SortBy(column);
        return dock;
    }

    private sealed class AdvancedProperty
    {
        public string Key { get; set; } = string.Empty;

        public string Value { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public bool IsUserDefined { get; init; }

        public bool HasDuplicate { get; set; }

        public required Border Row { get; init; }

        public TextBlock? KeyLabel { get; init; }

        public TextBox? KeyBox { get; init; }

        public required TextBox ValueBox { get; init; }
    }

    private AdvancedProperty CreateProperty(string key, string value, bool isUserDefined, string description)
    {
        var valueBox = new TextBox
        {
            Text = value,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };

        TextBlock? keyLabel = null;
        TextBox? keyBox = null;
        Control keyHost;
        if (isUserDefined)
        {
            keyBox = new TextBox { Text = key, VerticalAlignment = VerticalAlignment.Center };
            keyHost = keyBox;
        }
        else
        {
            keyLabel = new TextBlock { Text = key, VerticalAlignment = VerticalAlignment.Center };
            keyHost = keyLabel;
        }

        var grid = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            ColumnSpacing = 12,
            Children = { keyHost, valueBox },
        };
        Avalonia.Controls.Grid.SetColumn(keyHost, 0);
        Avalonia.Controls.Grid.SetColumn(valueBox, 1);
        var row = new Border { Child = grid, Padding = new Thickness(8, 4) };

        var property = new AdvancedProperty
        {
            Key = key,
            Value = value,
            Description = description,
            IsUserDefined = isUserDefined,
            Row = row,
            KeyLabel = keyLabel,
            KeyBox = keyBox,
            ValueBox = valueBox,
        };

        valueBox.TextChanged += (_, _) =>
        {
            property.Value = valueBox.Text ?? string.Empty;
            ApplyTypography(property);
            RefreshDescription(property);
            RefreshDuplicateMarks();
            MarkDirty();
        };
        if (keyBox is not null)
        {
            keyBox.TextChanged += (_, _) =>
            {
                property.Key = keyBox.Text ?? string.Empty;
                RefreshDuplicateMarks();
                MarkDirty();
            };
        }
        row.PointerPressed += (_, _) => SelectProperty(property);
        return property;
    }

    private void AddPropertyRow(string? key = null, string? value = null)
    {
        var property = CreateProperty(key ?? string.Empty, value ?? string.Empty, isUserDefined: true, description: string.Empty);
        _properties.Add(property);
        RenderRows();
        SelectProperty(property);
    }

    private void RemoveSelectedProperty()
    {
        if (_selectedProperty is null)
        {
            return;
        }

        _properties.Remove(_selectedProperty);
        _selectedProperty = null;
        RenderRows();
        RefreshDescription(null);
    }

    private void SelectProperty(AdvancedProperty property)
    {
        _selectedProperty = property;
        RenderRows();
        RefreshDescription(property);
    }

    private void SortBy(int column)
    {
        if (_sortColumn == column)
        {
            _sortDescending = !_sortDescending;
        }
        else
        {
            _sortColumn = column;
            _sortDescending = false;
        }

        RenderRows();
    }

    private void RenderRows()
    {
        _propertyRows.Children.Clear();
        var sorted = _properties.ToList();
        sorted.Sort(CompareProperties);
        for (var i = 0; i < sorted.Count; i++)
        {
            ApplyRowVisual(sorted[i], i);
            _propertyRows.Children.Add(sorted[i].Row);
        }

        RefreshDuplicateMarks();
    }

    /// <summary>返回当前属性表中重复出现（不区分大小写）的非空键；空键行不参与重复判定。</summary>
    private IReadOnlyList<string> DuplicatePropertyKeys()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var duplicates = new List<string>();
        foreach (var property in _properties)
        {
            var key = CurrentKey(property).Trim();
            if (key.Length == 0)
            {
                continue;
            }

            if (!seen.Add(key) && !duplicates.Contains(key, StringComparer.OrdinalIgnoreCase))
            {
                duplicates.Add(key);
            }
        }

        return duplicates;
    }

    /// <summary>把重复键所在行标红并挂提示；非重复行恢复默认前景色与提示。</summary>
    private void RefreshDuplicateMarks()
    {
        var duplicates = new HashSet<string>(DuplicatePropertyKeys(), StringComparer.OrdinalIgnoreCase);
        foreach (var property in _properties)
        {
            var key = CurrentKey(property).Trim();
            property.HasDuplicate = key.Length > 0 && duplicates.Contains(key);
            var mark = property.HasDuplicate;
            if (property.KeyBox is not null)
            {
                property.KeyBox.Foreground = mark ? Palette.Error : Palette.Text;
                ToolTip.SetTip(property.KeyBox, mark ? Ui.T("Connect Dialog Property Duplicate", key) : null);
            }

            ToolTip.SetTip(property.Row, mark ? Ui.T("Connect Dialog Property Duplicate", key) : null);
        }
    }

    private void ApplyRowVisual(AdvancedProperty property, int index)
    {
        var selected = ReferenceEquals(property, _selectedProperty);
        property.Row.Background = selected
            ? new SolidColorBrush(ConnectDialogParity.SelectionBackground)
            : index % 2 == 1 ? Palette.SurfaceAlt : Brushes.Transparent;
        ApplyTypography(property);
    }

    private static bool IsSet(AdvancedProperty property) =>
        property.IsUserDefined || !string.IsNullOrWhiteSpace(CurrentValue(property));

    private void ApplyTypography(AdvancedProperty property)
    {
        var weight = IsSet(property) ? FontWeight.SemiBold : FontWeight.Normal;
        if (property.KeyLabel is not null)
        {
            property.KeyLabel.FontWeight = weight;
        }

        if (property.KeyBox is not null)
        {
            property.KeyBox.FontWeight = weight;
        }
    }

    private int CompareProperties(AdvancedProperty? x, AdvancedProperty? y)
    {
        if (x is null && y is null)
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        int result;
        if (_sortColumn == 1)
        {
            result = StatusOrder(x).CompareTo(StatusOrder(y));
            if (result == 0)
            {
                result = string.Compare(CurrentValue(x), CurrentValue(y), StringComparison.OrdinalIgnoreCase);
            }
        }
        else
        {
            result = (x.IsUserDefined ? 1 : 0).CompareTo(y.IsUserDefined ? 1 : 0);
            if (result == 0)
            {
                result = (string.IsNullOrWhiteSpace(CurrentKey(x)) ? 1 : 0)
                    .CompareTo(string.IsNullOrWhiteSpace(CurrentKey(y)) ? 1 : 0);
                if (result == 0)
                {
                    result = string.Compare(CurrentKey(x), CurrentKey(y), StringComparison.OrdinalIgnoreCase);
                }
            }
        }

        return _sortDescending ? -result : result;
    }

    private static int StatusOrder(AdvancedProperty property) =>
        property.IsUserDefined ? 0 : !string.IsNullOrWhiteSpace(CurrentValue(property)) ? 1 : 2;

    private void RefreshDescription(AdvancedProperty? property)
    {
        if (_propertyDescription is null)
        {
            return;
        }

        var key = property is null ? null : CurrentKey(property).Trim();
        var description = ConnectionMetadataCatalog.Default.TryGetDescription(ProviderId, key, out var found)
            ? found
            : string.Empty;
        _propertyDescription.Text = string.IsNullOrEmpty(description)
            ? Ui.T("Connect Dialog Property Description Empty")
            : description;
        ToolTip.SetTip(_propertyDescription, string.IsNullOrEmpty(description) ? null : description);
    }

    private IReadOnlyDictionary<string, string> ReadProperties()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in _properties)
        {
            var key = CurrentKey(property).Trim();
            if (key.Length == 0)
            {
                continue;
            }

            result[key] = CurrentValue(property).Trim();
        }

        return result.Count == 0 ? new Dictionary<string, string>() : result;
    }

    private static string CurrentKey(AdvancedProperty property) =>
        property.KeyBox?.Text ?? property.Key;

    private static string CurrentValue(AdvancedProperty property) =>
        property.ValueBox.Text ?? property.Value;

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
            _properties.Add(CreateProperty(key, value, isUserDefined: true, description: string.Empty));
        }

        RenderRows();
    }

    /// <summary>按当前 provider 重建属性表：目录项打底，草稿里的额外键保留为用户定义行。</summary>
    private void RefreshAdvanced()
    {
        var existing = ReadProperties();
        var catalog = AdvancedPropertyCatalog.ForProvider(ProviderId);
        var rows = new List<AdvancedProperty>();
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in catalog)
        {
            existing.TryGetValue(entry.Key, out var value);
            rows.Add(CreateProperty(entry.Key, value ?? string.Empty, isUserDefined: false, entry.Description));
            known.Add(entry.Key);
        }

        foreach (var (key, value) in existing)
        {
            if (!known.Contains(key))
            {
                rows.Add(CreateProperty(key, value, isUserDefined: true, description: string.Empty));
            }
        }

        _properties.Clear();
        _properties.AddRange(rows);
        _selectedProperty = null;
        RenderRows();
        RefreshDescription(null);
    }
}
