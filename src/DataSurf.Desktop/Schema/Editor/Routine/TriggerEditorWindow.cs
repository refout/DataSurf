using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit;
using DataSurf.Abstractions;
using AvaloniaGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop.Schema.Editor.Routine;
/// <summary>
/// DataGrip 的 Create / Modify Trigger 对话框。
/// 触发器按 PostgreSQL 的 tgtype 位拆成时机、事件、行/语句和 WHEN 条件，
/// 修改时先 drop 再 create，避免 UPDATE OF 等属性在重建时丢失。
/// </summary>
internal sealed class TriggerEditorWindow : Window
{
    private sealed record Trigger(
        string Name,
        string Table,
        string Timing,
        bool Insert,
        bool Update,
        bool Delete,
        bool Truncate,
        bool Row,
        string UpdateColumns,
        string Function,
        string Condition,
        string Comment,
        string Definition);

    private readonly IDbSession _session;
    private readonly bool _create;
    private readonly string _schema;
    private readonly string? _originalName;
    private readonly string? _originalTable;
    private readonly Action<string>? _openInConsole;

    private readonly TextBox _name = new();
    private readonly ComboBox _table = new();
    private readonly ComboBox _timing = new();
    private readonly CheckBox _insert = new() { Content = "INSERT" };
    private readonly CheckBox _update = new() { Content = "UPDATE" };
    private readonly CheckBox _delete = new() { Content = "DELETE" };
    private readonly CheckBox _truncate = new() { Content = "TRUNCATE" };
    private readonly ComboBox _orientation = new();
    private readonly TextBox _updateColumns = new();
    private readonly ComboBox _function = new();
    private readonly TextBox _condition = new();
    private readonly TextBox _comment = new();
    private readonly ComboBox _triggerChoice = new();
    private readonly TextEditor _preview = new();
    private readonly TextBlock _error = new();
    private readonly Button _ok = new();
    private readonly TextBlock _headerTitle = new();
    private readonly TextBlock _triggerLabel = new();

    private IReadOnlyList<Trigger> _triggers = Array.Empty<Trigger>();
    private Trigger? _current;
    private string _originalComment = string.Empty;
    private bool _loading;
    private bool _busy;

    private TriggerEditorWindow(
        IDbSession session,
        bool create,
        string schema,
        string? trigger,
        string? table,
        Action<string>? openInConsole)
    {
        _session = session;
        _create = create;
        _schema = string.IsNullOrWhiteSpace(schema) ? "public" : schema;
        _originalName = trigger;
        _originalTable = table;
        _openInConsole = openInConsole;

        Title = create ? "新建触发器" : "修改触发器";
        Width = 840;
        Height = 700;
        MinWidth = 760;
        MinHeight = 600;
        CanResize = true;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        ConfigureText(_name);
        _name.Text = trigger ?? string.Empty;
        _name.IsVisible = create;
        _name.TextChanged += (_, _) =>
        {
            _headerTitle.Text = string.IsNullOrWhiteSpace(_name.Text) ? "(未命名)" : _name.Text;
            UpdatePreview();
        };

        _table.FontSize = 12;
        _table.Height = 28;
        _table.SelectionChanged += (_, _) => UpdatePreview();

        _timing.ItemsSource = new[] { "BEFORE", "AFTER", "INSTEAD OF" };
        _timing.SelectedIndex = 0;
        _timing.FontSize = 12;
        _timing.Height = 28;
        _timing.SelectionChanged += (_, _) => UpdatePreview();

        foreach (var check in new[] { _insert, _update, _delete, _truncate })
        {
            check.FontSize = 12;
            check.MinHeight = 26;
            check.IsCheckedChanged += (_, _) => UpdatePreview();
        }

        _orientation.ItemsSource = new[] { "ROW", "STATEMENT" };
        _orientation.SelectedIndex = 0;
        _orientation.FontSize = 12;
        _orientation.Height = 28;
        _orientation.SelectionChanged += (_, _) => UpdatePreview();

        ConfigureText(_updateColumns);
        _updateColumns.PlaceholderText = "UPDATE OF 列，逗号分隔，可留空";
        _updateColumns.TextChanged += (_, _) => UpdatePreview();

        _function.FontSize = 12;
        _function.Height = 28;
        _function.IsEditable = true;
        _function.SelectionChanged += (_, _) => UpdatePreview();
        _function.LostFocus += (_, _) => UpdatePreview();

        ConfigureText(_condition);
        _condition.PlaceholderText = "WHEN 条件，可留空";
        _condition.TextChanged += (_, _) => UpdatePreview();

        ConfigureText(_comment);
        _comment.Height = 48;
        _comment.AcceptsReturn = true;
        _comment.TextWrapping = TextWrapping.Wrap;
        _comment.TextChanged += (_, _) => UpdatePreview();

        _triggerLabel.Text = create ? "名称" : "触发器";
        _triggerLabel.FontSize = 12;
        _triggerLabel.Foreground = Palette.Muted;
        _triggerLabel.VerticalAlignment = VerticalAlignment.Center;
        _triggerLabel.IsVisible = true;

        _triggerChoice.FontSize = 12;
        _triggerChoice.Height = 28;
        _triggerChoice.IsVisible = !create;
        _triggerChoice.SelectionChanged += (_, _) =>
        {
            if (!_loading && _triggerChoice.SelectedItem is string selected)
            {
                var match = _triggers.FirstOrDefault(item =>
                    (item.Table + "." + item.Name).Equals(selected, StringComparison.Ordinal));
                if (match is not null)
                {
                    LoadTrigger(match);
                }
            }
        };

        _preview.IsReadOnly = true;
        _preview.ShowLineNumbers = false;
        _preview.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _preview.FontSize = 12;
        _preview.Background = Palette.SurfaceAlt;
        _preview.Foreground = Palette.Code;
        _preview.Padding = new Thickness(8, 6, 8, 6);

        _error.FontSize = 11;
        _error.Foreground = Palette.Error;
        _error.TextWrapping = TextWrapping.Wrap;
        _error.VerticalAlignment = VerticalAlignment.Center;
        _error.Margin = new Thickness(12, 0, 12, 0);
        _error.IsVisible = false;

        var root = new DockPanel { Background = Palette.Background };
        root.Children.Add(BuildFooter());
        root.Children.Add(BuildContent());
        Content = root;
        ClientSize = new Size(840, 700);
        KeyDown += OnKeyDown;
    }

    public static async Task<bool> ShowCreateAsync(
        Window owner,
        IDbSession session,
        string schema,
        Action<string>? openInConsole = null)
    {
        var window = new TriggerEditorWindow(session, true, schema, null, null, openInConsole);
        await window.InitializeAsync();
        return await window.ShowDialog<bool>(owner);
    }

    public static async Task<bool> ShowModifyAsync(
        Window owner,
        IDbSession session,
        string schema,
        string trigger,
        string? table,
        Action<string>? openInConsole = null)
    {
        var window = new TriggerEditorWindow(session, false, schema, trigger, table, openInConsole);
        await window.InitializeAsync();
        return await window.ShowDialog<bool>(owner);
    }

    internal static TriggerEditorWindow CreateForDebug(
        IDbSession session,
        bool create,
        string schema,
        string trigger)
        => new(session, create, schema, create ? null : trigger, null, null);

    internal Task InitializeForDebugAsync() => InitializeAsync();

    internal void SeedNewForDebug(string name, string table, string function)
    {
        _name.Text = name;
        _table.SelectedItem = table;
        _function.SelectedItem = function;
        _function.Text = function;
        _insert.IsChecked = true;
        _timing.SelectedIndex = 0;
        _orientation.SelectedIndex = 0;
        _comment.Text = "DataSurf probe trigger";
        UpdatePreview();
    }

    internal Task SubmitForDebugAsync() => SubmitAsync();

    private Control BuildContent()
    {
        _headerTitle.FontSize = 15;
        _headerTitle.FontWeight = FontWeight.SemiBold;
        _headerTitle.Text = _create ? "新建触发器" : (_originalName ?? string.Empty);

        var header = new StackPanel
        {
            Margin = new Thickness(16, 12, 16, 8),
            Spacing = 2,
            Children =
            {
                _headerTitle,
                new TextBlock
                {
                    Text = _schema + " 中的触发器",
                    FontSize = 11,
                    Foreground = Palette.Muted,
                },
            },
        };

        var form = new StackPanel
        {
            Spacing = 8,
            Margin = new Thickness(16, 0, 16, 10),
            Children =
            {
                Row(_triggerLabel, _triggerChoice, _name),
                Row("表", _table),
                Row("时机", _timing),
                EventsRow(),
                Row("方向", _orientation),
                Row("更新列", _updateColumns),
                Row("函数", _function),
                Row("条件", _condition),
                Row("注释", _comment),
            },
        };

        var preview = new Border
        {
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new DockPanel
            {
                Children =
                {
                    new TextBlock
                    {
                        Text = "预览",
                        FontSize = 11,
                        Foreground = Palette.Muted,
                        Margin = new Thickness(12, 6, 0, 6),
                    },
                    _preview,
                },
            },
        };
        DockPanel.SetDock(((DockPanel)preview.Child!).Children[0], Dock.Top);

        var splitter = new GridSplitter
        {
            Height = 1,
            Background = Palette.Border,
            ResizeDirection = GridResizeDirection.Rows,
        };
        var grid = new AvaloniaGrid
        {
            RowDefinitions = new RowDefinitions("Auto,11*,Auto,7*"),
            Children = { header, form, splitter, preview },
        };
        AvaloniaGrid.SetRow(header, 0);
        AvaloniaGrid.SetRow(form, 1);
        AvaloniaGrid.SetRow(splitter, 2);
        AvaloniaGrid.SetRow(preview, 3);
        return grid;
    }

    private Control EventsRow()
    {
        var events = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Children = { _insert, _update, _delete, _truncate },
        };
        return Row("事件", events);
    }

    private Control BuildFooter()
    {
        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 88 };
        cancel.Click += (_, _) => Close(false);

        var console = new Button { Content = "在控制台打开", MinWidth = 112 };
        console.Click += (_, _) =>
        {
            var statements = BuildStatements();
            if (statements.Count > 0)
            {
                _openInConsole?.Invoke(string.Join(Environment.NewLine + Environment.NewLine, statements));
            }
        };

        _ok.Content = _create ? "创建" : "保存";
        _ok.IsDefault = true;
        _ok.MinWidth = 88;
        _ok.Click += async (_, _) => await SubmitAsync();

        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { console, cancel, _ok },
        };
        var footer = new DockPanel
        {
            Height = 52,
            Background = Palette.Surface,
            LastChildFill = false,
        };
        DockPanel.SetDock(_error, Dock.Left);
        footer.Children.Add(_error);
        DockPanel.SetDock(right, Dock.Right);
        footer.Children.Add(right);
        var border = new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = footer,
        };
        DockPanel.SetDock(border, Dock.Bottom);
        return border;
    }

    private async Task InitializeAsync()
    {
        try
        {
            var tables = await _session.ExecuteWithParametersAsync(
                """
                select c.relname
                from pg_class c
                join pg_namespace n on n.oid = c.relnamespace
                where n.nspname = @p1 and c.relkind in ('r', 'p', 'v', 'm', 'f')
                order by c.relname
                """,
                new object?[] { _schema },
                SqlParameterStyle.Named,
                CancellationToken.None);
            var tableNames = tables.Rows.Select(static row => Text(row[0])).Where(static name => name.Length > 0).ToArray();
            _table.ItemsSource = tableNames;
            if (!_create && _originalTable is { Length: > 0 } && tableNames.Contains(_originalTable))
            {
                _table.SelectedItem = _originalTable;
            }
            else if (tableNames.Length > 0)
            {
                _table.SelectedIndex = 0;
            }

            var functions = await _session.ExecuteWithParametersAsync(
                """
                select p.proname
                from pg_proc p
                join pg_namespace n on n.oid = p.pronamespace
                where n.nspname = @p1 and p.prorettype = 'trigger'::regtype
                order by p.proname
                """,
                new object?[] { _schema },
                SqlParameterStyle.Named,
                CancellationToken.None);
            var functionNames = functions.Rows.Select(static row => Text(row[0])).Where(static name => name.Length > 0).ToArray();
            _function.ItemsSource = functionNames;
            if (functionNames.Length > 0)
            {
                _function.SelectedIndex = 0;
                _function.Text = functionNames[0];
            }
        }
        catch (ProviderException)
        {
            // 表和函数列表读不到时仍允许手工输入。
        }

        if (_create)
        {
            _insert.IsChecked = true;
            UpdatePreview();
            _name.Focus();
            return;
        }

        try
        {
            var result = await _session.ExecuteWithParametersAsync(
                """
                select t.tgname,
                       c.relname,
                       t.tgtype::int,
                       coalesce((
                           select string_agg(a.attname, ', ' order by u.ordinality)
                           from unnest(t.tgattr) with ordinality as u(attnum, ordinality)
                           join pg_attribute a on a.attrelid = t.tgrelid and a.attnum = u.attnum
                       ), ''),
                       p.proname,
                       coalesce(pg_get_expr(t.tgqual, t.tgrelid), ''),
                       coalesce(obj_description(t.oid, 'pg_trigger'), ''),
                       pg_get_triggerdef(t.oid, true)
                from pg_trigger t
                join pg_class c on c.oid = t.tgrelid
                join pg_namespace n on n.oid = c.relnamespace
                join pg_proc p on p.oid = t.tgfoid
                where n.nspname = @p1 and t.tgname = @p2 and not t.tgisinternal
                order by c.relname
                """,
                new object?[] { _schema, _originalName },
                SqlParameterStyle.Named,
                CancellationToken.None);

            if (result.Rows.Count == 0)
            {
                ShowError("触发器不存在或无权查看：" + _schema + "." + _originalName);
                _ok.IsEnabled = false;
                return;
            }

            _triggers = result.Rows.Select(row =>
            {
                var bits = Convert.ToInt32(row[2], CultureInfo.InvariantCulture);
                return new Trigger(
                    Text(row[0]),
                    Text(row[1]),
                    (bits & 2) != 0 ? "BEFORE" : (bits & 64) != 0 ? "INSTEAD OF" : "AFTER",
                    (bits & 4) != 0,
                    (bits & 16) != 0,
                    (bits & 8) != 0,
                    (bits & 32) != 0,
                    (bits & 1) != 0,
                    Text(row[3]),
                    Text(row[4]),
                    Text(row[5]),
                    Text(row[6]),
                    Text(row[7]));
            }).ToArray();

            _loading = true;
            _triggerChoice.ItemsSource = _triggers.Select(static item => item.Table + "." + item.Name).ToArray();
            _triggerChoice.SelectedIndex = 0;
            _loading = false;
            LoadTrigger(_triggers[0]);
        }
        catch (Exception ex)
        {
            ShowError("读取触发器失败：" + ex.Message);
            _ok.IsEnabled = false;
        }
    }

    private void LoadTrigger(Trigger trigger)
    {
        _current = trigger;
        _loading = true;
        _name.Text = trigger.Name;
        _table.SelectedItem = trigger.Table;
        if (_table.SelectedItem is null)
        {
            _table.ItemsSource = ((string[])_table.ItemsSource!).Append(trigger.Table).ToArray();
            _table.SelectedItem = trigger.Table;
        }

        _timing.SelectedItem = trigger.Timing;
        _insert.IsChecked = trigger.Insert;
        _update.IsChecked = trigger.Update;
        _delete.IsChecked = trigger.Delete;
        _truncate.IsChecked = trigger.Truncate;
        _orientation.SelectedItem = trigger.Row ? "ROW" : "STATEMENT";
        _updateColumns.Text = trigger.UpdateColumns;
        _function.SelectedItem = trigger.Function;
        _function.Text = trigger.Function;
        _condition.Text = trigger.Condition;
        _comment.Text = trigger.Comment;
        _originalComment = trigger.Comment;
        _headerTitle.Text = trigger.Name;
        _loading = false;
        _error.IsVisible = false;
        _ok.IsEnabled = true;
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        if (_loading)
        {
            return;
        }

        var statements = BuildStatements();
        _preview.Text = statements.Count == 0
            ? string.Empty
            : string.Join(Environment.NewLine + Environment.NewLine, statements);
        if (statements.Count > 0)
        {
            _error.IsVisible = false;
            _ok.IsEnabled = true;
        }
    }

    private async Task SubmitAsync()
    {
        if (_busy)
        {
            return;
        }

        var statements = BuildStatements();
        if (statements.Count == 0)
        {
            ShowError("触发器名称、表和函数不能为空，且至少选择一个事件");
            return;
        }

        _busy = true;
        _ok.IsEnabled = false;
        _error.IsVisible = false;
        try
        {
            var began = false;
            try
            {
                await _session.BeginAsync(CancellationToken.None);
                began = true;
            }
            catch (ProviderException)
            {
                // 单语句 provider 逐条执行。
            }

            try
            {
                foreach (var statement in statements)
                {
                    await _session.ExecuteAsync(statement, CancellationToken.None);
                }

                if (began)
                {
                    await _session.CommitAsync(CancellationToken.None);
                }
            }
            catch
            {
                if (began)
                {
                    try
                    {
                        await _session.RollbackAsync(CancellationToken.None);
                    }
                    catch (Exception)
                    {
                        // 回滚失败不能掩盖原始错误。
                    }
                }

                throw;
            }

            Close(true);
        }
        catch (Exception ex)
        {
            ShowError("执行失败：" + ex.Message);
        }
        finally
        {
            _busy = false;
            _ok.IsEnabled = true;
        }
    }

    private List<string> BuildStatements()
    {
        var statements = new List<string>();
        var name = (_name.Text ?? string.Empty).Trim();
        var table = _table.SelectedItem as string ?? _table.Text ?? string.Empty;
        var function = (_function.SelectedItem as string ?? _function.Text ?? string.Empty).Trim();
        if (name.Length == 0 || table.Length == 0 || function.Length == 0)
        {
            return statements;
        }

        if (_insert.IsChecked != true && _update.IsChecked != true
            && _delete.IsChecked != true && _truncate.IsChecked != true)
        {
            return statements;
        }

        var events = new List<string>();
        if (_insert.IsChecked == true)
        {
            events.Add("insert");
        }

        if (_update.IsChecked == true)
        {
            var columns = (_updateColumns.Text ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(Quote)
                .ToArray();
            events.Add(columns.Length == 0 ? "update" : "update of " + string.Join(", ", columns));
        }

        if (_delete.IsChecked == true)
        {
            events.Add("delete");
        }

        if (_truncate.IsChecked == true)
        {
            events.Add("truncate");
        }

        if (!_create && _current is not null)
        {
            statements.Add("drop trigger " + Quote(_current.Name)
                           + " on " + QName(_schema, _current.Table) + ";");
        }

        var timing = (_timing.SelectedItem as string ?? "BEFORE").ToLowerInvariant();
        var orientation = (_orientation.SelectedItem as string ?? "ROW") == "ROW" ? "row" : "statement";
        var condition = (_condition.Text ?? string.Empty).Trim();
        var sql = "create trigger " + Quote(name) + Environment.NewLine
                  + timing + " " + string.Join(" or ", events) + Environment.NewLine
                  + "on " + QName(_schema, table) + Environment.NewLine
                  + "for each " + orientation + Environment.NewLine
                  + (condition.Length == 0 ? string.Empty : "when (" + condition + ")" + Environment.NewLine)
                  + "execute function " + QName(_schema, function) + "();";
        statements.Add(sql);

        var comment = (_comment.Text ?? string.Empty).Trim();
        if (comment.Length > 0 && (!comment.Equals(_originalComment, StringComparison.Ordinal) || !_create))
        {
            statements.Add("comment on trigger " + Quote(name)
                           + " on " + QName(_schema, table) + " is " + Literal(comment) + ";");
        }

        return statements;
    }

    private void ShowError(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close(false);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            _ = SubmitAsync();
            e.Handled = true;
        }
    }

    private static Control Row(string label, Control control) =>
        Row(new TextBlock
        {
            Text = label,
            FontSize = 12,
            Foreground = Palette.Muted,
            VerticalAlignment = label == "注释" ? VerticalAlignment.Top : VerticalAlignment.Center,
            Margin = label == "注释" ? new Thickness(0, 6, 0, 0) : default,
        }, control);

    private static Control Row(TextBlock label, params Control[] controls)
    {
        var grid = new AvaloniaGrid
        {
            ColumnDefinitions = new ColumnDefinitions("110,*"),
        };
        AvaloniaGrid.SetColumn(label, 0);
        grid.Children.Add(label);
        if (controls.Length == 1)
        {
            AvaloniaGrid.SetColumn(controls[0], 1);
            grid.Children.Add(controls[0]);
        }
        else
        {
            var inner = new StackPanel();
            foreach (var control in controls)
            {
                inner.Children.Add(control);
            }

            AvaloniaGrid.SetColumn(inner, 1);
            grid.Children.Add(inner);
        }

        return grid;
    }

    private static void ConfigureText(TextBox box)
    {
        box.FontSize = 12;
        box.Height = 28;
        box.MinHeight = 28;
        box.Padding = new Thickness(6, 0, 6, 0);
        box.HorizontalAlignment = HorizontalAlignment.Stretch;
    }

    private static string Text(object? value) =>
        value is null or DBNull ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;

    private static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private static string QName(string schema, string name) => Quote(schema) + "." + Quote(name);

    private static string Literal(string value) =>
        value.Length == 0 ? "null" : "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
}
