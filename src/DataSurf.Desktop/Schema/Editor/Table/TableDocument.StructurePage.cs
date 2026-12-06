using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema.Editor.Table;

internal sealed partial class TableDocument
{
    /// <summary>列管理的入口按钮：图标加隐藏数量，Flyout 每次打开按当前列重建。</summary>
    private Control BuildColumnsButton()
    {
        _hiddenBadge.FontSize = 10;
        _hiddenBadge.Foreground = Palette.Muted;
        _hiddenBadge.VerticalAlignment = VerticalAlignment.Center;

        _columnsButton.Classes.Add("icon");
        _columnsButton.Content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            Children = { Icons.View("columns", Tokens.Icon, Palette.Text), _hiddenBadge },
        };
        ToolTip.SetTip(_columnsButton, "列管理：显隐、排序、固定首列");

        var flyout = new MenuFlyout();
        flyout.Opening += (_, _) => FillColumnsFlyout(flyout);
        _columnsButton.Flyout = flyout;
        return _columnsButton;
    }

    /// <summary>自检：把列管理弹层打开，供截图复核。</summary>
    internal void DebugOpenColumns()
    {
        if (_columnsButton.Flyout is { } flyout)
        {
            flyout.ShowAt(_columnsButton);
        }
    }

    private void FillColumnsFlyout(MenuFlyout flyout)
    {
        flyout.Items.Clear();
        var names = _grid.ColumnNames;
        if (names.Count == 0)
        {
            flyout.Items.Add(new MenuItem { Header = "还没有结果集", IsEnabled = false });
            return;
        }

        var layout = TableColumnStates.Get(Key);
        for (var i = 0; i < names.Count; i++)
        {
            var index = i;
            var name = names[i];
            var box = new CheckBox
            {
                Content = name,
                IsChecked = _grid.IsColumnVisible(index),
                Margin = new Thickness(0, 1, 0, 1),
            };
            box.IsCheckedChanged += (_, _) =>
            {
                _grid.SetColumnVisible(index, box.IsChecked == true);
                PersistColumnLayout();
            };

            var up = new Button { Content = Icons.View("chevron-up", Tokens.IconSmall, Palette.Muted), Classes = { "icon" } };
            up.Click += (_, _) =>
            {
                var position = _grid.DisplayPosition(index);
                _grid.MoveColumn(index, position - 1);
                PersistColumnLayout();
                FillColumnsFlyout(flyout);
            };
            var down = new Button { Content = Icons.View("chevron-down", Tokens.IconSmall, Palette.Muted), Classes = { "icon" } };
            down.Click += (_, _) =>
            {
                var position = _grid.DisplayPosition(index);
                _grid.MoveColumn(index, position + 1);
                PersistColumnLayout();
                FillColumnsFlyout(flyout);
            };

            var row = new DockPanel { LastChildFill = true };
            var arrows = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 0,
                Children = { up, down },
            };
            DockPanel.SetDock(arrows, Dock.Right);
            row.Children.Add(arrows);
            row.Children.Add(box);
            flyout.Items.Add(new MenuItem { Header = row });
        }

        var freeze = new CheckBox { Content = "固定首列", IsChecked = layout.FreezeFirst, Margin = new Thickness(0, 6, 0, 0) };
        freeze.IsCheckedChanged += (_, _) =>
        {
            _freezeFirst = freeze.IsChecked == true;
            _grid.FreezeFirstColumn(_freezeFirst);
            PersistColumnLayout();
        };
        flyout.Items.Add(new Separator());
        flyout.Items.Add(new MenuItem { Header = freeze });

        var showAll = new MenuItem { Header = "全部显示" };
        showAll.Click += (_, _) =>
        {
            for (var i = 0; i < _grid.ColumnNames.Count; i++)
            {
                _grid.SetColumnVisible(i, true);
            }

            PersistColumnLayout();
            FillColumnsFlyout(flyout);
        };
        flyout.Items.Add(showAll);
    }

    /// <summary>显隐与顺序按列名保存，重查后按名字还原，不跟着列序号漂。</summary>
    private void PersistColumnLayout(IReadOnlyList<string>? displayOrder = null)
    {
        var names = _grid.ColumnNames;
        var hidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < names.Count; i++)
        {
            if (!_grid.IsColumnVisible(i))
            {
                hidden.Add(names[i]);
            }
        }

        var freeze = _freezeFirst;
        var order = displayOrder ?? _grid.DisplayColumnNames;
        TableColumnStates.Save(Key, new ColumnLayout(hidden, order.ToList(), freeze));
        _hiddenBadge.Text = hidden.Count > 0 ? hidden.Count.ToString() : string.Empty;
    }

    private void ApplyColumnLayout()
    {
        var layout = TableColumnStates.Get(Key);
        if (layout.Order.Count > 0)
        {
            _applyingLayout = true;
            try
            {
                _grid.ReorderByNames(layout.Order);
            }
            finally
            {
                _applyingLayout = false;
            }
        }

        var names = _grid.ColumnNames;
        for (var i = 0; i < names.Count; i++)
        {
            _grid.SetColumnVisible(i, !layout.Hidden.Contains(names[i]));
        }

        _freezeFirst = layout.FreezeFirst;
        _grid.FreezeFirstColumn(_freezeFirst);
        _hiddenBadge.Text = layout.Hidden.Count > 0 ? layout.Hidden.Count.ToString() : string.Empty;
    }

    /// <summary>自检：模拟把某列拖到指定位置，再重查验证顺序按名字还原。</summary>
    internal async Task DebugDragColumnAsync(int index, int target)
    {
        _grid.MoveColumn(index, target);
        PersistColumnLayout(_grid.DisplayColumnNames);
        Console.WriteLine("DRAG_SAVED=" + string.Join(",", _grid.DisplayColumnNames));
        await ReloadAsync();
        await Task.Delay(300);
        Console.WriteLine("DRAG_RELOADED=" + string.Join(",", _grid.DisplayColumnNames));
    }

    /// <summary>结果集不带主键标记时，回查一次列元数据；视图没有主键就返回空。</summary>
    private async Task<IReadOnlyList<ColumnInfo>> LoadColumnsAsync()
    {
        try
        {
            return await _session.GetColumnsAsync(_schema, _table, CancellationToken.None);
        }
        catch (ProviderException)
        {
            return Array.Empty<ColumnInfo>();
        }
    }

    /// <summary>外键元数据；失败就当没有，不影响看数据。</summary>
    private async Task<IReadOnlyList<ForeignKeyInfo>> LoadForeignKeysAsync()
    {
        try
        {
            return await _session.GetForeignKeysAsync(_schema, _table, CancellationToken.None);
        }
        catch (ProviderException)
        {
            return Array.Empty<ForeignKeyInfo>();
        }
    }

    internal IReadOnlyList<ForeignKeyInfo> ForeignKeysForTest => _foreignKeys;
}
