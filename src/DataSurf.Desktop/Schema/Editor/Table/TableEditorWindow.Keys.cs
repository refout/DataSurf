using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using AvaloniaGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop.Schema.Editor.Table;

internal sealed partial class TableEditorWindow
{

    private Control BuildKeyEditor(int index)
    {
        if (index < 0 || index >= _draft.Keys.Count)
        {
            return BuildEmptyCategory(NodeKind.Keys);
        }

        var key = _draft.Keys[index];
        var grid = FormGrid(4);
        AddText(grid, 0, "名称", key.Name, value =>
        {
            key.Name = value;
            UpdateTreeLabel(new EditorNode(NodeKind.Key, index));
        });
        AddCheck(grid, 1, string.Empty, "主键", key.Primary, value =>
        {
            key.Primary = value;
            if (value)
            {
                foreach (var other in _draft.Keys.Where(other => !ReferenceEquals(other, key)))
                {
                    other.Primary = false;
                }
            }
        });
        AddCheck(grid, 2, string.Empty, "可延迟", key.Deferrable, value => key.Deferrable = value);
        AddCheck(grid, 3, string.Empty, "初始延迟", key.InitiallyDeferred, value => key.InitiallyDeferred = value);
        return new StackPanel
        {
            Spacing = 10,
            Children = { grid, BuildColumnList("键列", key.Columns, null) },
        };
    }

    private Control BuildIndexEditor(int index)
    {
        if (index < 0 || index >= _draft.Indexes.Count)
        {
            return BuildEmptyCategory(NodeKind.Indexes);
        }

        var item = _draft.Indexes[index];
        var grid = FormGrid(5);
        AddText(grid, 0, "名称", item.Name, value =>
        {
            item.Name = value;
            UpdateTreeLabel(new EditorNode(NodeKind.Index, index));
        });
        AddCheck(grid, 1, string.Empty, "唯一", item.Unique, value => item.Unique = value);
        AddCombo(grid, 2, "方法", item.Method, IndexMethods, value => item.Method = value);
        AddText(grid, 3, "条件", item.Where, value => item.Where = value);
        AddText(grid, 4, "注释", item.Comment, value => item.Comment = value);
        return new StackPanel
        {
            Spacing = 10,
            Children = { grid, BuildColumnList("索引列", item.Columns, null) },
        };
    }

    private Control BuildForeignKeyEditor(int index)
    {
        if (index < 0 || index >= _draft.ForeignKeys.Count)
        {
            return BuildEmptyCategory(NodeKind.ForeignKeys);
        }

        var key = _draft.ForeignKeys[index];
        var grid = FormGrid(6);
        AddText(grid, 0, "名称", key.Name, value =>
        {
            key.Name = value;
            UpdateTreeLabel(new EditorNode(NodeKind.ForeignKey, index));
        });
        var target = tableNamesForTarget();
        AddCombo(grid, 1, "目标表", TargetText(key), target, value => _ = ChangeTargetAsync(key, value));
        AddCombo(grid, 2, "删除时", key.OnDelete, TableDdlBuilder.Actions, value => key.OnDelete = value);
        AddCombo(grid, 3, "更新时", key.OnUpdate, TableDdlBuilder.Actions, value => key.OnUpdate = value);
        AddText(grid, 4, "注释", key.Comment, value => key.Comment = value);
        AddControl(grid, 5, "列", BuildForeignKeyColumns(key));
        return grid;
    }

    private IReadOnlyList<string> tableNamesForTarget() =>
        _tableNames.Count == 0
            ? new[] { _draft.Schema + "." + _draft.Name }
            : _tableNames;

    private string TargetText(ForeignKeyDraft key) =>
        string.IsNullOrWhiteSpace(key.RefTable) ? string.Empty : key.RefSchema + "." + key.RefTable;

    private async Task ChangeTargetAsync(ForeignKeyDraft key, string text)
    {
        ParseTarget(text, out var schema, out var table);
        if (key.RefSchema.Equals(schema, StringComparison.OrdinalIgnoreCase)
            && key.RefTable.Equals(table, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        key.RefSchema = schema;
        key.RefTable = table;
        key.Pairs.Clear();
        await LoadTargetColumnsAsync(schema, table);
        if (key.Pairs.Count == 0 && _draft.Columns.Count > 0)
        {
            var targetColumns = await GetTargetColumnsAsync(schema, table);
            key.Pairs.Add(new ForeignKeyColumnPair(_draft.Columns[0].Name, targetColumns.FirstOrDefault() ?? string.Empty));
        }

        RefreshTree(_selected);
        RefreshEditor();
        UpdatePreview();
    }

    private async Task<IReadOnlyList<string>> GetTargetColumnsAsync(string schema, string table)
    {
        var cacheKey = schema + "." + table;
        if (_targetColumnCache.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        try
        {
            var columns = await _session.GetColumnsAsync(schema, table, CancellationToken.None);
            var names = columns.Select(column => column.Name).ToArray();
            _targetColumnCache[cacheKey] = names;
            return names;
        }
        catch (Exception)
        {
            var empty = Array.Empty<string>();
            _targetColumnCache[cacheKey] = empty;
            return empty;
        }
    }

    private async Task LoadTargetColumnsAsync(string schema, string table)
    {
        if (string.IsNullOrWhiteSpace(table))
        {
            return;
        }

        await GetTargetColumnsAsync(schema, table);
    }

    private Control BuildForeignKeyColumns(ForeignKeyDraft key)
    {
        var panel = new StackPanel { Spacing = 3 };
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 1 };
        var add = IconButton("plus", "添加列", () =>
        {
            var targetColumns = _targetColumnCache.TryGetValue(key.RefSchema + "." + key.RefTable, out var cached)
                ? cached
                : Array.Empty<string>();
            key.Pairs.Add(new ForeignKeyColumnPair(
                _draft.Columns.FirstOrDefault()?.Name ?? string.Empty,
                targetColumns.FirstOrDefault() ?? string.Empty));
            RefreshTree(_selected);
            RefreshEditor();
            UpdatePreview();
        });
        var remove = IconButton("minus", "删除列", () =>
        {
            if (key.Pairs.Count > 0)
            {
                key.Pairs.RemoveAt(key.Pairs.Count - 1);
                RefreshTree(_selected);
                RefreshEditor();
                UpdatePreview();
            }
        });
        toolbar.Children.Add(add);
        toolbar.Children.Add(remove);
        panel.Children.Add(toolbar);

        var targetColumns = _targetColumnCache.TryGetValue(key.RefSchema + "." + key.RefTable, out var target)
            ? target
            : key.Pairs.Select(pair => pair.RefColumn).ToArray();
        for (var i = 0; i < key.Pairs.Count; i++)
        {
            var pairIndex = i;
            var pair = key.Pairs[pairIndex];
            var row = new AvaloniaGrid
            {
                ColumnDefinitions = new ColumnDefinitions("*,*,24"),
                Margin = new Thickness(0, 0, 0, 2),
            };
            var source = ColumnCombo(_draft.Columns.Select(column => column.Name), pair.Column,
                value =>
                {
                    if (pairIndex < key.Pairs.Count)
                    {
                        key.Pairs[pairIndex] = key.Pairs[pairIndex] with { Column = value };
                    }
                });
            var targetBox = AddInlineCombo(pair.RefColumn, targetColumns, value =>
            {
                if (pairIndex < key.Pairs.Count)
                {
                    key.Pairs[pairIndex] = key.Pairs[pairIndex] with { RefColumn = value };
                }
            });
            row.Children.Add(source);
            row.Children.Add(targetBox);
            AvaloniaGrid.SetColumn(targetBox, 1);
            var removeRow = new Button
            {
                Classes = { "icon" },
                Content = Icons.View("minus", 12, Palette.Muted),
            };
            removeRow.Click += (_, _) =>
            {
                if (pairIndex < key.Pairs.Count)
                {
                    key.Pairs.RemoveAt(pairIndex);
                    RefreshTree(_selected);
                    RefreshEditor();
                    UpdatePreview();
                }
            };
            row.Children.Add(removeRow);
            AvaloniaGrid.SetColumn(removeRow, 2);
            panel.Children.Add(row);
        }

        if (key.Pairs.Count == 0)
        {
            panel.Children.Add(new TextBlock
            {
                Text = "没有列",
                FontSize = 11,
                Foreground = Palette.Faint,
            });
        }

        return panel;
    }

    private Control BuildColumnList(string label, List<string> columns, Action? changed)
    {
        var panel = new StackPanel { Spacing = 3 };
        var header = new DockPanel { Height = 24 };
        var labelBlock = new TextBlock
        {
            Text = label,
            FontSize = 11,
            Foreground = Palette.Faint,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 1 };
        var add = IconButton("plus", "添加列", () =>
        {
            var next = _draft.Columns.FirstOrDefault(column =>
                !columns.Contains(column.Name, StringComparer.OrdinalIgnoreCase))?.Name
                ?? _draft.Columns.FirstOrDefault()?.Name
                ?? string.Empty;
            columns.Add(next);
            changed?.Invoke();
            RefreshTree(_selected);
            RefreshEditor();
            UpdatePreview();
        });
        var remove = IconButton("minus", "删除列", () =>
        {
            if (columns.Count > 0)
            {
                columns.RemoveAt(columns.Count - 1);
                changed?.Invoke();
                RefreshTree(_selected);
                RefreshEditor();
                UpdatePreview();
            }
        });
        toolbar.Children.Add(add);
        toolbar.Children.Add(remove);
        DockPanel.SetDock(toolbar, Dock.Right);
        header.Children.Add(toolbar);
        header.Children.Add(labelBlock);
        panel.Children.Add(header);

        var sourceColumns = _draft.Columns.Select(column => column.Name).ToArray();
        for (var i = 0; i < columns.Count; i++)
        {
            var row = new AvaloniaGrid
            {
                ColumnDefinitions = new ColumnDefinitions("*,24"),
                Margin = new Thickness(0, 0, 0, 2),
            };
            var index = i;
            var combo = ColumnCombo(sourceColumns, columns[index], value =>
            {
                if (index < columns.Count)
                {
                    columns[index] = value;
                    changed?.Invoke();
                }
            });
            row.Children.Add(combo);
            var removeRow = new Button
            {
                Classes = { "icon" },
                Content = Icons.View("minus", 12, Palette.Muted),
            };
            removeRow.Click += (_, _) =>
            {
                if (index < columns.Count)
                {
                    columns.RemoveAt(index);
                    changed?.Invoke();
                    RefreshTree(_selected);
                    RefreshEditor();
                    UpdatePreview();
                }
            };
            row.Children.Add(removeRow);
            AvaloniaGrid.SetColumn(removeRow, 1);
            panel.Children.Add(row);
        }

        if (columns.Count == 0)
        {
            panel.Children.Add(new TextBlock
            {
                Text = "没有列",
                FontSize = 11,
                Foreground = Palette.Faint,
            });
        }

        return panel;
    }

    private Control BuildCheckEditor(int index)
    {
        if (index < 0 || index >= _draft.Checks.Count)
        {
            return BuildEmptyCategory(NodeKind.Checks);
        }

        var check = _draft.Checks[index];
        var grid = FormGrid(3);
        AddText(grid, 0, "名称", check.Name, value =>
        {
            check.Name = value;
            UpdateTreeLabel(new EditorNode(NodeKind.Check, index));
        });
        AddText(grid, 1, "注释", check.Comment, value => check.Comment = value);
        AddText(grid, 2, "表达式", check.Expression, value => check.Expression = value);
        return grid;
    }

    private static void ParseTarget(string text, out string schema, out string table)
    {
        var trimmed = text.Trim().Trim('"');
        var dot = trimmed.LastIndexOf('.');
        if (dot > 0)
        {
            schema = trimmed[..dot].Trim('"');
            table = trimmed[(dot + 1)..].Trim('"');
            return;
        }

        schema = "public";
        table = trimmed.Trim('"');
    }
}
