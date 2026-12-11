using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;
using AvaloniaGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop.Schema.Editor.Table;

internal sealed partial class TableEditorWindow
{

    private Control BuildEditorFrame()
    {
        _editorTitle.FontSize = 13;
        _editorTitle.FontWeight = FontWeight.SemiBold;
        _editorTitle.Foreground = Palette.Success;
        _editorTitle.VerticalAlignment = VerticalAlignment.Center;
        _editorTitle.TextTrimming = TextTrimming.CharacterEllipsis;

        var headerText = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        headerText.Children.Add(_editorGlyph);
        headerText.Children.Add(_editorTitle);

        var header = new Border
        {
            Height = 38,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(14, 0, 12, 0),
            Child = headerText,
        };

        var stack = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(header, Dock.Top);
        stack.Children.Add(header);
        stack.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Content = _editorHost,
        });

        var frame = new Border
        {
            Background = Palette.Surface,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Child = stack,
        };
        AvaloniaGrid.SetColumn(frame, 1);
        return frame;
    }

    private Control BuildToolbar()
    {
        var add = new Button
        {
            Classes = { "icon" },
            Content = IconWithCorner("plus", "chevron-down", Palette.Text, 7),
            Flyout = new MenuFlyout
            {
                Items =
                {
                    AddItem("列", NodeKind.Column),
                    AddItem("键", NodeKind.Key),
                    AddItem("索引", NodeKind.Index),
                    AddItem("外键", NodeKind.ForeignKey),
                    AddItem("检查", NodeKind.Check),
                },
            },
        };
        ToolTip.SetTip(add, Ui.T("Add Object"));

        var remove = IconButton("minus", Ui.T("Delete"), () => RemoveSelected());
        var up = IconButton("chevron-up", Ui.T("Move Up"), () => MoveSelected(-1));
        var down = IconButton("chevron-down", Ui.T("Move Down"), () => MoveSelected(1));
        var duplicate = IconButton("file-text", Ui.T("Copy"), () => DuplicateSelected());
        var revert = IconButton("undo", Ui.T("Revert All Changes"), () => RevertToSnapshotForDebug());
        var apply = IconButton("refresh", Ui.T("Apply Structure Changes"), () => _ = ConfirmAsync());

        var toolbar = new Border
        {
            Height = 34,
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 2,
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Children = { add, remove, up, down, duplicate, revert, apply },
            },
        };
        return toolbar;
    }

    private MenuItem AddItem(string header, NodeKind kind)
    {
        var item = new MenuItem { Header = header, Icon = Icons.View("plus", 13, Palette.Muted) };
        item.Click += (_, _) => AddObject(kind);
        return item;
    }

    private Button IconButton(string icon, string tip, Action click)
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.View(icon, Tokens.IconSize, Palette.Text),
        };
        ToolTip.SetTip(button, tip);
        button.Click += (_, _) => click();
        return button;
    }

    private static Control IconWithCorner(string icon, string corner, IBrush brush, double cornerSize)
    {
        var panel = new AvaloniaGrid { Width = Tokens.IconSize, Height = Tokens.IconSize };
        var main = Icons.View(icon, Tokens.IconSize, brush);
        var chevron = Icons.View(corner, cornerSize, brush);
        main.HorizontalAlignment = HorizontalAlignment.Left;
        main.VerticalAlignment = VerticalAlignment.Top;
        chevron.HorizontalAlignment = HorizontalAlignment.Right;
        chevron.VerticalAlignment = VerticalAlignment.Bottom;
        panel.Children.Add(main);
        panel.Children.Add(chevron);
        return panel;
    }

    private Control BuildFooter()
    {
        var cancel = new Button
        {
            Content = Ui.T("Cancel"),
            MinWidth = 72,
            Height = 28,
            FontSize = 12,
            Margin = new Thickness(0, 0, 8, 0),
        };
        cancel.Click += (_, _) => Close(false);
        cancel.IsCancel = true;

        _ok.Content = Ui.T("OK");
        _ok.MinWidth = 72;
        _ok.Height = 28;
        _ok.FontSize = 12;
        _ok.Background = Palette.Accent;
        _ok.Foreground = Brushes.White;
        _ok.IsDefault = true;
        _ok.Click += async (_, _) => await ConfirmAsync();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 0,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0),
            Children = { cancel, _ok },
        };
        DockPanel.SetDock(actions, Dock.Right);

        var footer = new Border
        {
            Height = 42,
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new DockPanel
            {
                LastChildFill = true,
                Children = { actions, _error },
            },
        };
        DockPanel.SetDock(footer, Dock.Bottom);
        return footer;
    }

    private Border BuildPreviewPanel()
    {
        var header = new DockPanel
        {
            Height = 26,
            Margin = new Thickness(10, 0, 8, 0),
            LastChildFill = true,
        };
        var toggle = new Button
        {
            Classes = { "icon" },
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 4,
                Children =
                {
                    Icons.View("chevron-down", 12, Palette.Muted),
                    new TextBlock
                    {
                        Text = Ui.T("Preview"),
                        FontSize = 12,
                        Foreground = Palette.Muted,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            },
        };
        ToolTip.SetTip(toggle, Ui.T("Toggle Preview"));
        toggle.Click += (_, _) =>
        {
            _previewVisible = !_previewVisible;
            _bodyGrid.RowDefinitions[2].Height = _previewVisible ? new GridLength(190) : new GridLength(0);
            _previewSplitter.IsVisible = _previewVisible;
            _previewPanel.IsVisible = _previewVisible;
        };
        DockPanel.SetDock(toggle, Dock.Left);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        if (_openInConsole is not null)
        {
            var open = new Button
            {
                Classes = { "icon" },
                Content = Icons.View("chevron-right", Tokens.IconSize, Palette.Muted),
            };
            ToolTip.SetTip(open, Ui.T("Open In Console"));
            open.Click += (_, _) =>
            {
                _openInConsole(_preview.Text ?? string.Empty);
                Close(false);
            };
            actions.Children.Add(open);
        }

        header.Children.Add(toggle);
        header.Children.Add(actions);

        var border = new Border
        {
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new DockPanel
            {
                LastChildFill = true,
                Children =
                {
                    header,
                    new Border
                    {
                        BorderBrush = Palette.Border,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(3),
                        Margin = new Thickness(8, 0, 8, 8),
                        Child = _preview,
                    },
                },
            },
        };
        DockPanel.SetDock(header, Dock.Top);
        return border;
    }

    private void RefreshTree(EditorNode? select = null)
    {
        _suppressSelection = true;
        _treeLabels.Clear();
        _tree.Items.Clear();

        var root = MakeNode(
            new EditorNode(NodeKind.Table),
            string.IsNullOrWhiteSpace(_draft.Name) ? Ui.T("Untitled") : _draft.Name,
            "table",
            Palette.TextStrong,
            bold: true,
            tip: "表");
        root.IsExpanded = true;
        _tree.Items.Add(root);

        AddCategory(root, NodeKind.Columns, "columns", "列", _draft.Columns.Count);
        foreach (var item in _draft.Columns.Select((column, index) => (column, index)))
        {
            AddChild(root, NodeKind.Column, item.index, item.column.Name, "column",
                item.column.DataType, Palette.Identifier);
        }

        AddCategory(root, NodeKind.Keys, "key", "键", _draft.Keys.Count);
        foreach (var item in _draft.Keys.Select((key, index) => (key, index)))
        {
            AddChild(root, NodeKind.Key, item.index, item.key.Name, "key",
                item.key.Primary ? "PRIMARY KEY" : "UNIQUE", Palette.Warning);
        }

        AddCategory(root, NodeKind.ForeignKeys, "link", "外键", _draft.ForeignKeys.Count);
        foreach (var item in _draft.ForeignKeys.Select((key, index) => (key, index)))
        {
            AddChild(root, NodeKind.ForeignKey, item.index, item.key.Name, "link",
                item.key.RefTable, Palette.Identifier);
        }

        AddCategory(root, NodeKind.Indexes, "index", "索引", _draft.Indexes.Count);
        foreach (var item in _draft.Indexes.Select((index, itemIndex) => (index, itemIndex)))
        {
            AddChild(root, NodeKind.Index, item.itemIndex, item.index.Name, "index",
                item.index.Unique ? "UNIQUE" : string.Empty, Palette.Muted);
        }

        AddCategory(root, NodeKind.Checks, "check", "检查", _draft.Checks.Count);
        foreach (var item in _draft.Checks.Select((check, index) => (check, index)))
        {
            AddChild(root, NodeKind.Check, item.index, item.check.Name, "check",
                string.Empty, Palette.Run);
        }

        var target = select ?? _selected;
        var node = FindNode(root, target);
        if (node is not null)
        {
            node.IsSelected = true;
            node.BringIntoView();
        }
        else
        {
            root.IsSelected = true;
        }

        _suppressSelection = false;
    }

    private void AddCategory(TreeViewItem parent, NodeKind kind, string icon, string label, int count)
    {
        var node = MakeNode(new EditorNode(kind), label, icon, Palette.Text, count: count,
            tip: label + " · " + count);
        node.IsExpanded = true;
        parent.Items.Add(node);
    }

    private void AddChild(
        TreeViewItem parent,
        NodeKind kind,
        int index,
        string name,
        string icon,
        string detail,
        IBrush brush)
    {
        var node = MakeNode(new EditorNode(kind, index), string.IsNullOrWhiteSpace(name) ? Ui.T("Untitled") : name,
            icon, brush, detail: detail);
        // 分类节点的 Index 固定 -1，子节点按真实索引定位；把子节点放进对应分类下。
        var category = FindCategory(parent, kind);
        (category ?? parent).Items.Add(node);
    }

    private static TreeViewItem? FindCategory(TreeViewItem root, NodeKind childKind)
    {
        var categoryKind = childKind switch
        {
            NodeKind.Column => NodeKind.Columns,
            NodeKind.Key => NodeKind.Keys,
            NodeKind.ForeignKey => NodeKind.ForeignKeys,
            NodeKind.Index => NodeKind.Indexes,
            NodeKind.Check => NodeKind.Checks,
            _ => NodeKind.Table,
        };
        return root.Items.OfType<TreeViewItem>()
            .FirstOrDefault(item => item.Tag is EditorNode node && node.Kind == categoryKind);
    }

    private TreeViewItem MakeNode(
        EditorNode tag,
        string text,
        string icon,
        IBrush color,
        bool bold = false,
        string? detail = null,
        int? count = null,
        string? tip = null)
    {
        var label = new TextBlock
        {
            Text = text,
            FontSize = 12,
            FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
            Foreground = color,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        _treeLabels[tag] = label;

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            VerticalAlignment = VerticalAlignment.Center,
        };
        header.Children.Add(Icons.View(icon, Tokens.IconSize, color));
        header.Children.Add(label);
        if (!string.IsNullOrWhiteSpace(detail))
        {
            header.Children.Add(new TextBlock
            {
                Text = detail,
                FontSize = 11,
                Foreground = Palette.Faint,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(3, 0, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
        }

        if (count is not null)
        {
            header.Children.Add(new TextBlock
            {
                Text = count.Value.ToString(),
                FontSize = 11,
                Foreground = Palette.Faint,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        var item = new TreeViewItem
        {
            Header = header,
            Tag = tag,
        };
        if (!string.IsNullOrWhiteSpace(tip))
        {
            ToolTip.SetTip(item, tip);
        }

        return item;
    }

    private static TreeViewItem? FindNode(TreeViewItem root, EditorNode target)
    {
        if (root.Tag is EditorNode node && node == target)
        {
            return root;
        }

        foreach (var child in root.Items.OfType<TreeViewItem>())
        {
            var found = FindNode(child, target);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    private ComboBox ColumnCombo(IEnumerable<string> items, string value, Action<string> changed)
    {
        var combo = new ComboBox
        {
            ItemsSource = items.ToArray(),
            SelectedItem = value,
            IsEditable = true,
            Text = value,
            MinHeight = 26,
            Height = 26,
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var revision = _editorRevision;
        combo.SelectionChanged += (_, _) =>
        {
            if (revision != _editorRevision)
            {
                return;
            }

            if (combo.SelectedItem is string selected)
            {
                changed(selected);
                UpdatePreview();
            }
        };
        combo.LostFocus += (_, _) =>
        {
            if (revision == _editorRevision
                && !string.IsNullOrEmpty(combo.Text)
                && !string.Equals(combo.Text, value, StringComparison.Ordinal))
            {
                changed(combo.Text!);
                UpdatePreview();
            }
        };
        return combo;
    }

    private Control BuildEmptyCategory(NodeKind kind)
    {
        var label = kind switch
        {
            NodeKind.Columns => "列",
            NodeKind.Keys => "键",
            NodeKind.ForeignKeys => "外键",
            NodeKind.Indexes => "索引",
            NodeKind.Checks => "检查",
            _ => "对象",
        };
        var button = new Button
        {
            Content = "添加" + label,
            MinWidth = 90,
            Height = 28,
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        button.Click += (_, _) => AddObject(kind switch
        {
            NodeKind.Columns => NodeKind.Column,
            NodeKind.Keys => NodeKind.Key,
            NodeKind.ForeignKeys => NodeKind.ForeignKey,
            NodeKind.Indexes => NodeKind.Index,
            NodeKind.Checks => NodeKind.Check,
            _ => NodeKind.Column,
        });
        return new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new TextBlock
                {
                    Text = "没有" + label,
                    FontSize = 12,
                    Foreground = Palette.Muted,
                },
                button,
            },
        };
    }

    private static AvaloniaGrid FormGrid(int rows)
    {
        var definitions = new RowDefinitions();
        for (var i = 0; i < rows; i++)
        {
            definitions.Add(new RowDefinition(GridLength.Auto));
        }

        return new AvaloniaGrid
        {
            ColumnDefinitions = new ColumnDefinitions("112,*"),
            RowDefinitions = definitions,
        };
    }

    private void AddText(
        AvaloniaGrid grid,
        int row,
        string label,
        string value,
        Action<string> changed,
        bool multiline = false)
    {
        var box = new TextBox
        {
            Text = value,
            MinHeight = multiline ? 52 : 28,
            Height = multiline ? 52 : 28,
            FontSize = 12,
            Padding = new Thickness(6, 0, 6, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
            AcceptsReturn = multiline,
            TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var revision = _editorRevision;
        box.TextChanged += (_, _) =>
        {
            if (revision != _editorRevision)
            {
                return;
            }

            changed(box.Text ?? string.Empty);
            UpdatePreview();
        };
        AddControl(grid, row, label, box);
    }

    private void AddCombo(
        AvaloniaGrid grid,
        int row,
        string label,
        string value,
        IReadOnlyList<string> items,
        Action<string> changed)
    {
        AddControl(grid, row, label, AddInlineCombo(value, items, changed));
    }

    private ComboBox AddInlineCombo(string value, IReadOnlyList<string> items, Action<string> changed)
    {
        var combo = new ComboBox
        {
            ItemsSource = items,
            SelectedItem = string.IsNullOrEmpty(value) ? null : value,
            IsEditable = true,
            Text = value,
            MinHeight = 28,
            Height = 28,
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var revision = _editorRevision;
        combo.SelectionChanged += (_, _) =>
        {
            if (revision != _editorRevision)
            {
                return;
            }

            if (combo.SelectedItem is string selected)
            {
                changed(selected);
                UpdatePreview();
            }
        };
        combo.LostFocus += (_, _) =>
        {
            if (revision == _editorRevision
                && !string.IsNullOrEmpty(combo.Text)
                && !string.Equals(combo.Text, value, StringComparison.Ordinal))
            {
                changed(combo.Text!);
                UpdatePreview();
            }
        };
        return combo;
    }

    private void AddCheck(
        AvaloniaGrid grid,
        int row,
        string label,
        string content,
        bool value,
        Action<bool> changed)
    {
        var check = new CheckBox
        {
            Content = content,
            IsChecked = value,
            FontSize = 12,
            MinHeight = 28,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var revision = _editorRevision;
        check.IsCheckedChanged += (_, _) =>
        {
            if (revision != _editorRevision)
            {
                return;
            }

            changed(check.IsChecked == true);
            UpdatePreview();
        };
        AddControl(grid, row, label, check);
    }

    private static void AddControl(AvaloniaGrid grid, int row, string label, Control control)
    {
        var labelBlock = new TextBlock
        {
            Text = label,
            FontSize = 13,
            Foreground = Palette.Text,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 6),
        };
        grid.Children.Add(labelBlock);
        AvaloniaGrid.SetColumn(labelBlock, 0);
        AvaloniaGrid.SetRow(labelBlock, row);
        control.Margin = new Thickness(control.Margin.Left, control.Margin.Top, control.Margin.Right, 6);
        grid.Children.Add(control);
        AvaloniaGrid.SetColumn(control, 1);
        AvaloniaGrid.SetRow(control, row);
    }
}
