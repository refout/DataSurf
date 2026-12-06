using Avalonia.Controls;
using Avalonia.Layout;

namespace DataSurf.Desktop.Schema.Editor.Table;

internal sealed partial class TableEditorWindow
{

    private Control BuildTableEditor()
    {
        var grid = FormGrid(6);
        AddText(grid, 0, "名称", _draft.Name, value =>
        {
            _draft.Name = value;
            UpdateTreeLabel(new EditorNode(NodeKind.Table));
        });
        AddText(grid, 1, "注释", _draft.Comment, value => _draft.Comment = value);
        AddCombo(grid, 2, "持久性", _draft.Persistence, PersistenceOptions, value => _draft.Persistence = value);
        AddCombo(grid, 3, "表空间", _draft.Tablespace, Array.Empty<string>(), value => _draft.Tablespace = value);
        AddCombo(grid, 4, "所有者", _draft.Owner, Array.Empty<string>(), value => _draft.Owner = value);
        AddText(grid, 5, "选项", _draft.Options, value => _draft.Options = value);
        if (_provider.Equals("sqlite", StringComparison.OrdinalIgnoreCase))
        {
            grid.Children.Clear();
            var sqliteGrid = FormGrid(2);
            AddText(sqliteGrid, 0, "名称", _draft.Name, value =>
            {
                _draft.Name = value;
                UpdateTreeLabel(new EditorNode(NodeKind.Table));
            });
            AddText(sqliteGrid, 1, "注释", _draft.Comment, value => _draft.Comment = value);
            return sqliteGrid;
        }

        return grid;
    }

    private Control BuildColumnEditor(int index)
    {
        if (index < 0 || index >= _draft.Columns.Count)
        {
            return BuildEmptyCategory(NodeKind.Columns);
        }

        var column = _draft.Columns[index];
        var types = _provider.Equals("sqlite", StringComparison.OrdinalIgnoreCase) ? SqliteTypes : PostgresTypes;
        var grid = FormGrid(7);
        AddText(grid, 0, "名称", column.Name, value =>
        {
            column.Name = value;
            UpdateTreeLabel(new EditorNode(NodeKind.Column, index));
        });
        AddText(grid, 1, "注释", column.Comment, value => column.Comment = value);
        AddCombo(grid, 2, "数据类型", column.DataType, types, value => column.DataType = value);
        AddCheck(grid, 3, string.Empty, "非空", column.NotNull, value => column.NotNull = value);
        AddText(grid, 4, "默认表达式", column.DefaultExpression, value => column.DefaultExpression = value);

        AddControl(grid, 5, "标识", BuildIdentityControl(column));
        AddText(grid, 6, "标识参数", IdentitySummary(column), value => ParseIdentitySummary(column, value));
        return grid;
    }

    private Control BuildIdentityControl(ColumnDraft column)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var combo = AddInlineCombo(column.IdentityKind, new[] { string.Empty, "BY DEFAULT", "ALWAYS" },
            value => column.IdentityKind = value);
        combo.Width = 150;
        var enabled = new CheckBox
        {
            Content = "标识",
            IsChecked = column.IdentityKind.Length > 0,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
        };
        enabled.IsCheckedChanged += (_, _) =>
        {
            if (enabled.IsChecked == true)
            {
                if (column.IdentityKind.Length == 0)
                {
                    column.IdentityKind = "BY DEFAULT";
                    combo.SelectedItem = "BY DEFAULT";
                    combo.Text = "BY DEFAULT";
                }
            }
            else
            {
                column.IdentityKind = string.Empty;
                combo.SelectedItem = null;
                combo.Text = string.Empty;
            }

            UpdatePreview();
        };
        panel.Children.Add(combo);
        panel.Children.Add(enabled);
        return panel;
    }

    private static string IdentitySummary(ColumnDraft column)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(column.IdentityStart))
        {
            parts.Add("START " + column.IdentityStart);
        }

        if (!string.IsNullOrWhiteSpace(column.IdentityIncrement))
        {
            parts.Add("INCREMENT " + column.IdentityIncrement);
        }

        if (!string.IsNullOrWhiteSpace(column.IdentityMin))
        {
            parts.Add("MIN " + column.IdentityMin);
        }

        if (!string.IsNullOrWhiteSpace(column.IdentityMax))
        {
            parts.Add("MAX " + column.IdentityMax);
        }

        if (!string.IsNullOrWhiteSpace(column.IdentityCache))
        {
            parts.Add("CACHE " + column.IdentityCache);
        }

        if (column.IdentityCycle)
        {
            parts.Add("CYCLE");
        }

        return string.Join(" ", parts);
    }

    private static void ParseIdentitySummary(ColumnDraft column, string value)
    {
        column.IdentityStart = string.Empty;
        column.IdentityIncrement = string.Empty;
        column.IdentityMin = string.Empty;
        column.IdentityMax = string.Empty;
        column.IdentityCache = string.Empty;
        column.IdentityCycle = false;
        foreach (var token in value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var upper = token.ToUpperInvariant();
            if (upper == "CYCLE")
            {
                column.IdentityCycle = true;
            }
        }

        var matches = System.Text.RegularExpressions.Regex.Matches(
            value,
            @"(?i)(START|INCREMENT|MIN|MAX|CACHE)\s+(-?\d+)");
        foreach (System.Text.RegularExpressions.Match match in matches)
        {
            var key = match.Groups[1].Value.ToUpperInvariant();
            var number = match.Groups[2].Value;
            switch (key)
            {
                case "START":
                    column.IdentityStart = number;
                    break;
                case "INCREMENT":
                    column.IdentityIncrement = number;
                    break;
                case "MIN":
                    column.IdentityMin = number;
                    break;
                case "MAX":
                    column.IdentityMax = number;
                    break;
                case "CACHE":
                    column.IdentityCache = number;
                    break;
            }
        }
    }
}
