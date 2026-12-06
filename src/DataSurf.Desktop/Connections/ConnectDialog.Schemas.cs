using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace DataSurf.Desktop.Connections;

/// <summary>Schemas 分页：勾选要在结构树里加载的模式；数据库切换后重新拉清单。</summary>
internal sealed partial class ConnectDialog
{
    private ScrollViewer BuildSchemasPage() => Page(BuildSchemaList());

    private Control BuildSchemaList()
    {
        var panel = new StackPanel { Spacing = 8 };
        if (_databases is { Count: > 1 })
        {
            var database = new ComboBox
            {
                ItemsSource = _databases,
                SelectedItem = _currentDatabase ?? _databases[0],
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            _databaseChoice = database;
            database.SelectionChanged += async (_, _) =>
            {
                if (database.SelectedItem is not string selected || _schemaLoader is null)
                {
                    return;
                }

                _database.Text = selected;
                _schemaStatus.Text = "正在读取 " + selected + " 的模式…";
                _schemaStatus.IsVisible = true;
                try
                {
                    _allSchemas = await _schemaLoader(selected);
                    _schemaStatus.IsVisible = false;
                    RenderSchemas();
                }
                catch (Exception ex)
                {
                    _schemaStatus.Text = "读取模式失败：" + ex.Message;
                    _schemaStatus.IsVisible = true;
                }
            };
            panel.Children.Add(Row("数据库", database));
        }

        var selectAll = new Button
        {
            Content = "全选",
            Height = 26,
            MinHeight = 26,
            Padding = new Thickness(10, 0),
        };
        selectAll.Click += (_, _) =>
        {
            foreach (var check in _schemaChecks.Values)
            {
                check.IsChecked = true;
            }
        };
        var selectNone = new Button
        {
            Content = "全不选",
            Height = 26,
            MinHeight = 26,
            Padding = new Thickness(10, 0),
        };
        selectNone.Click += (_, _) =>
        {
            foreach (var check in _schemaChecks.Values)
            {
                check.IsChecked = false;
            }
        };
        panel.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { selectAll, selectNone },
        });
        panel.Children.Add(_schemaStatus);
        panel.Children.Add(_schemaListHost);
        RenderSchemas();
        return panel;
    }

    private void RenderSchemas()
    {
        _schemaChecks.Clear();
        _schemaListHost.Children.Clear();
        if (_allSchemas is null)
        {
            _schemaStatus.Text = "当前连接没有可读取的模式列表。保存后可在结构树里用“选择模式”调整。";
            _schemaStatus.IsVisible = true;
            return;
        }

        if (_allSchemas.Count == 0)
        {
            _schemaStatus.Text = "这个数据库没有模式。";
            _schemaStatus.IsVisible = true;
            return;
        }

        _schemaStatus.IsVisible = false;
        foreach (var schema in _allSchemas)
        {
            var check = new CheckBox
            {
                Content = schema,
                IsChecked = !_hiddenSchemas.Contains(schema),
                FontSize = 12,
                MinHeight = 26,
            };
            _schemaChecks[schema] = check;
            _schemaListHost.Children.Add(check);
        }
    }
}
