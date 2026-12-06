using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Editing;

namespace DataSurf.Desktop.Grid.Editing;
/// <summary>
/// 插入一行：按表结构给每个字段一个输入框。留空表示走默认值，勾 NULL 表示显式写空。
/// 自增/有默认值的主键默认留空，避免和数据库生成值打架。
/// </summary>
internal sealed class InsertRowWindow : Window
{
    private readonly List<Entry> _entries = new();
    private readonly TextBlock _error;

    private InsertRowWindow(
        string schema,
        string table,
        IReadOnlyList<ColumnInfo> columns,
        IReadOnlyDictionary<string, object?>? initial = null)
    {
        Title = "插入行";
        Width = 680;
        Height = 600;
        MinWidth = 600;
        MinHeight = 440;
        CanResize = true;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _error = new TextBlock { FontSize = 11, Foreground = Palette.Error, IsVisible = false };

        var form = new StackPanel { Spacing = 10 };
        foreach (var column in columns)
        {
            var entry = new Entry(column);
            if (initial is not null && initial.TryGetValue(column.Name, out var initialValue))
            {
                entry.SetInitial(initialValue);
            }

            _entries.Add(entry);
            form.Children.Add(entry.View);
        }

        if (columns.Count == 0)
        {
            form.Children.Add(new TextBlock
            {
                Text = "没有读到列信息，无法插入。",
                FontSize = 12,
                Foreground = Palette.Muted,
            });
        }

        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 84, Height = 30 };
        var insert = new Button { Content = "插入", IsDefault = true, MinWidth = 84, Height = 30 };
        cancel.Click += (_, _) => Close(null);
        insert.Click += (_, _) => Submit();

        var header = new Border
        {
            Padding = new Thickness(18, 12),
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new TextBlock { Text = "插入行", FontSize = 15, FontWeight = FontWeight.SemiBold },
                    new TextBlock
                    {
                        Text = (string.IsNullOrWhiteSpace(schema) ? string.Empty : schema + ".") + table,
                        FontSize = 11,
                        Foreground = Palette.Muted,
                    },
                },
            },
        };

        var footer = new Border
        {
            Padding = new Thickness(18, 10),
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    _error,
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 8,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Children = { cancel, insert },
                    },
                },
            },
        };

        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        root.Children.Add(new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = new Thickness(18, 14),
                Spacing = 10,
                Children = { form },
            },
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        });
        Content = root;

        Opened += (_, _) => _entries.FirstOrDefault(static entry => entry.IsEditable)?.Focus();
    }

    public static Task<IReadOnlyList<CellChange>?> ShowAsync(
        Window owner,
        string schema,
        string table,
        IReadOnlyList<ColumnInfo> columns,
        IReadOnlyDictionary<string, object?>? initial = null) =>
        new InsertRowWindow(schema, table, columns, initial).ShowDialog<IReadOnlyList<CellChange>?>(owner);

    internal static Window ForTest(string schema, string table, IReadOnlyList<ColumnInfo> columns) =>
        new InsertRowWindow(schema, table, columns);

    private void Submit()
    {
        var values = new List<CellChange>();
        foreach (var entry in _entries)
        {
            if (!entry.IsEditable)
            {
                continue;
            }

            if (entry.IsNull)
            {
                values.Add(new CellChange(entry.Column.Name, null));
                continue;
            }

            var text = entry.Text;
            if (string.IsNullOrEmpty(text))
            {
                continue;
            }

            values.Add(new CellChange(entry.Column.Name, text));
        }

        var missing = _entries
            .Where(static entry => entry.IsEditable
                                   && !entry.Column.Nullable
                                   && entry.Column.DefaultValue is null
                                   && !entry.Column.IsIdentity
                                   && string.IsNullOrEmpty(entry.Text))
            .Select(static entry => entry.Column.Name)
            .ToArray();
        if (missing.Length > 0)
        {
            _error.Text = "必填列不能留空：" + string.Join("、", missing.Take(4));
            _error.IsVisible = true;
            return;
        }

        Close(values);
    }

    private sealed class Entry
    {
        private readonly TextBox _value;
        private readonly CheckBox _null;

        public Entry(ColumnInfo column)
        {
            Column = column;
            var editable = !column.IsIdentity;
            IsEditable = editable;
            _value = new TextBox
            {
                PlaceholderText = column.IsIdentity
                    ? "自增，留空"
                    : column.DefaultValue is { Length: > 0 }
                        ? "留空 = " + column.DefaultValue
                        : column.Nullable ? "留空 = NULL" : "必填",
                IsEnabled = editable,
                MinHeight = 30,
            };
            _null = new CheckBox
            {
                Content = "NULL",
                IsEnabled = editable && column.Nullable,
                VerticalAlignment = VerticalAlignment.Center,
            };
            _null.IsCheckedChanged += (_, _) =>
            {
                _value.IsEnabled = editable && _null.IsChecked != true;
            };

            var labels = new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new TextBlock { Text = column.Name, FontSize = 12, FontWeight = FontWeight.SemiBold },
                    new TextBlock
                    {
                        Text = column.TypeName + (column.IsPrimaryKey ? " · PK" : string.Empty)
                               + (column.IsIdentity ? " · 自增" : string.Empty),
                        FontSize = 10,
                        Foreground = Palette.Faint,
                    },
                },
            };

            var grid = new Avalonia.Controls.Grid
            {
                ColumnDefinitions = new ColumnDefinitions("208,12,*,12,72"),
            };
            Avalonia.Controls.Grid.SetColumn(labels, 0);
            grid.Children.Add(labels);
            Avalonia.Controls.Grid.SetColumn(_value, 2);
            grid.Children.Add(_value);
            Avalonia.Controls.Grid.SetColumn(_null, 4);
            grid.Children.Add(_null);
            View = grid;
        }

        public ColumnInfo Column { get; }

        public bool IsEditable { get; }

        public bool IsNull => _null.IsChecked == true;

        public string? Text => _value.Text;

        public Control View { get; }

        public void SetInitial(object? value)
        {
            if (!IsEditable || value is null or DBNull)
            {
                return;
            }

            _value.Text = value switch
            {
                byte[] bytes => Convert.ToBase64String(bytes),
                IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
                _ => value.ToString(),
            };
        }

        public void Focus()
        {
            if (IsEditable)
            {
                _value.Focus();
            }
        }
    }
}
