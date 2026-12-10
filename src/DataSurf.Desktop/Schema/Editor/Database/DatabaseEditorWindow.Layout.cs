using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaGrid = Avalonia.Controls.Grid;


namespace DataSurf.Desktop.Schema.Editor.Database;

internal sealed partial class DatabaseEditorWindow
{
    private Control BuildContent()
    {
        _body = new AvaloniaGrid
        {
            RowDefinitions = new RowDefinitions("*,4,205"),
        };
        var form = new Border
        {
            Background = Palette.Surface,
            Padding = new Thickness(14, 12, 14, 8),
            Child = new ScrollViewer
            {
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
                Content = BuildForm(),
            },
        };
        _body.Children.Add(form);
        AvaloniaGrid.SetRow(form, 0);

        _splitter = new GridSplitter
        {
            Height = 4,
            Background = Palette.Border,
            ResizeDirection = GridResizeDirection.Rows,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        _body.Children.Add(_splitter);
        AvaloniaGrid.SetRow(_splitter, 1);

        _previewPanel = BuildPreviewPanel();
        _body.Children.Add(_previewPanel);
        AvaloniaGrid.SetRow(_previewPanel, 2);
        return _body;
    }

    private Control BuildForm()
    {
        var panel = new StackPanel { Spacing = 6 };
        var form = new AvaloniaGrid
        {
            ColumnDefinitions = new ColumnDefinitions("104,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,Auto,Auto"),
        };
        AddRow(form, 0, "Name", _name);
        AddRow(form, 1, "Comment", _comment);

        var checks = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 18,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _template, _allowConnections },
        };
        AddRow(form, 2, string.Empty, checks);
        AddRow(form, 3, "Tablespace", _tablespace);
        AddRow(form, 4, "Owner", _owner);

        var grantsHeader = new DockPanel { Height = 26, Margin = new Thickness(0, 6, 0, 0) };
        var grantsLabel = new TextBlock
        {
            Text = "Grants",
            FontSize = 12,
            Foreground = Palette.Text,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 1 };
        toolbar.Children.Add(SmallIcon("plus", "添加授权", AddGrant));
        toolbar.Children.Add(SmallIcon("minus", "删除授权", RemoveGrant));
        DockPanel.SetDock(toolbar, Dock.Right);
        grantsHeader.Children.Add(toolbar);
        grantsHeader.Children.Add(grantsLabel);

        var grantBox = new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Background = Palette.SurfaceAlt,
            MinHeight = 102,
            MaxHeight = 160,
            Padding = new Thickness(0, 2, 0, 2),
            Child = _grants,
        };
        AddRow(form, 5, string.Empty, grantsHeader);
        AddRow(form, 6, string.Empty, grantBox);
        panel.Children.Add(form);
        return panel;
    }

    private static void AddRow(AvaloniaGrid grid, int row, string label, Control control)
    {
        var text = new TextBlock
        {
            Text = label,
            FontSize = 13,
            Foreground = Palette.Text,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 6),
        };
        grid.Children.Add(text);
        AvaloniaGrid.SetRow(text, row);
        AvaloniaGrid.SetColumn(text, 0);
        control.Margin = new Thickness(control.Margin.Left, control.Margin.Top, control.Margin.Right, 6);
        grid.Children.Add(control);
        AvaloniaGrid.SetRow(control, row);
        AvaloniaGrid.SetColumn(control, 1);
    }

    private Button SmallIcon(string icon, string tip, Action click)
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.View(icon, 13, Palette.Muted),
        };
        ToolTip.SetTip(button, tip);
        button.Click += (_, _) => click();
        return button;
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
                        Text = "预览",
                        FontSize = 12,
                        Foreground = Palette.Muted,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            },
        };
        toggle.Click += (_, _) =>
        {
            _previewVisible = !_previewVisible;
            _body.RowDefinitions[2].Height = _previewVisible ? new GridLength(205) : new GridLength(0);
            _splitter.IsVisible = _previewVisible;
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
            ToolTip.SetTip(open, "在查询控制台中打开");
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

    private Control BuildFooter()
    {
        var cancel = new Button
        {
            Content = "取消",
            MinWidth = 72,
            Height = 28,
            FontSize = 12,
            Margin = new Thickness(0, 0, 8, 0),
        };
        cancel.Click += (_, _) => Close(false);

        _ok.Content = "确定";
        _ok.MinWidth = 72;
        _ok.Height = 28;
        _ok.FontSize = 12;
        _ok.Background = Palette.Accent;
        _ok.Foreground = Brushes.White;
        _ok.Click += async (_, _) => await ConfirmAsync();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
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
}
