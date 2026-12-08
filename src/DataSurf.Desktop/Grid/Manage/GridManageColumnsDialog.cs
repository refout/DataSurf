using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.Manage;

/// <summary>
/// 列管理面板：列出当前结果集全部列（含已隐藏列），逐列勾选可见性。
/// 勾选实时预览到网格；确定保留预览结果，取消把勾选与可见性一并还原到打开时的快照。
/// </summary>
internal sealed class GridManageColumnsDialog : Window
{
    private readonly ResultGridView _view;
    private readonly ColumnManageModel _model;
    private readonly TextBox _search;
    private readonly StackPanel _rows;
    private readonly Dictionary<int, CheckBox> _checks = [];

    private GridManageColumnsDialog(ResultGridView view, ColumnManageModel model)
    {
        _view = view;
        _model = model;
        Title = Ui.T("Grid Manage Columns");
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        // TODO(colmanage): 面板宽高、行高、勾选框尺寸与列距待 DataGrip 实拍量值后定；当前走控件默认密度，不设编数值。

        _search = new TextBox
        {
            PlaceholderText = Ui.T("Grid Manage Columns Search Placeholder"),
            Margin = new Thickness(12, 12, 12, 6),
        };
        _search.TextChanged += (_, _) => ApplyFilter();

        var selectAll = new Button { Content = Ui.T("Select All"), MinWidth = 84 };
        selectAll.Click += (_, _) => SetAll(true);
        var hideAll = new Button { Content = Ui.T("Grid Manage Columns Hide All"), MinWidth = 84 };
        hideAll.Click += (_, _) => SetAll(false);
        var restore = new Button { Content = Ui.T("Grid Manage Columns Restore"), MinWidth = 84 };
        restore.Click += (_, _) => RestoreSnapshot();
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(12, 0, 12, 8),
            Children = { selectAll, hideAll, restore },
        };

        _rows = new StackPanel { Margin = new Thickness(12, 0, 12, 12) };
        BuildRows();

        var ok = new Button { Content = Ui.T("OK"), MinWidth = 88, IsDefault = true };
        ok.Click += (_, _) => Close(true);
        var cancel = new Button { Content = Ui.T("Cancel"), MinWidth = 80, IsCancel = true };
        cancel.Click += (_, _) => Cancel();
        var footer = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(12, 0, 12, 12),
            Children = { ok, cancel },
        };

        var root = new DockPanel();
        DockPanel.SetDock(_search, Dock.Top);
        DockPanel.SetDock(actions, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(_search);
        root.Children.Add(actions);
        root.Children.Add(footer);
        root.Children.Add(new ScrollViewer { Content = _rows, Background = Brushes.Transparent });
        Content = root;
    }

    /// <summary>以模态方式打开面板；确定返回 true，取消或 Esc 返回 false。</summary>
    public static Task<bool?> ShowAsync(Window owner, ResultGridView view, ColumnManageModel model) =>
        new GridManageColumnsDialog(view, model).ShowDialog<bool?>(owner);

    private void BuildRows()
    {
        foreach (var entry in _model.Entries)
        {
            var check = new CheckBox
            {
                IsChecked = entry.Visible,
                Margin = new Thickness(0, 2, 0, 2),
                Content = BuildRowContent(entry),
            };
            var captured = entry.Index;
            check.Click += (_, _) =>
            {
                var visible = check.IsChecked == true;
                _model.SetChecked(captured, visible);
                _view.SetColumnVisible(captured, visible);
            };
            _checks[entry.Index] = check;
            _rows.Children.Add(check);
        }
    }

    private static Control BuildRowContent(ColumnManageEntry entry)
    {
        var glyph = new TextBlock
        {
            Text = entry.Glyph,
            FontSize = 9,
            Foreground = Palette.Faint,
            Width = 12,
            Margin = new Thickness(0, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center,
        };
        ToolTip.SetTip(glyph, entry.TypeName);
        var name = new TextBlock
        {
            Text = entry.Name,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var panel = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(glyph, Dock.Left);
        panel.Children.Add(glyph);
        panel.Children.Add(name);
        return panel;
    }

    private void ApplyFilter()
    {
        var matched = _model.Filter(_search.Text).Select(static entry => entry.Index).ToHashSet();
        foreach (var pair in _checks)
        {
            pair.Value.IsVisible = matched.Contains(pair.Key);
        }
    }

    private void SetAll(bool visible)
    {
        _model.CheckAll(visible);
        foreach (var entry in _model.Entries)
        {
            _view.SetColumnVisible(entry.Index, visible);
            _checks[entry.Index].IsChecked = visible;
        }
    }

    private void RestoreSnapshot()
    {
        _model.RestoreSnapshot();
        _view.ApplyColumnVisibility(_model.Snapshot);
        foreach (var entry in _model.Entries)
        {
            _checks[entry.Index].IsChecked = _model.IsChecked(entry.Index);
        }
    }

    private void Cancel()
    {
        _view.ApplyColumnVisibility(_model.Snapshot);
        Close(false);
    }
}
