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
/// DataGrip 的 Create / Modify Function / Procedure 对话框。
/// PostgreSQL 的函数体以 <c>pg_get_functiondef</c> 返回的完整 DDL 为准，
/// 修改时直接执行这份 DDL，避免把参数、返回类型和语言拆散后重新拼错。
/// </summary>
internal sealed class RoutineEditorWindow : Window
{
    private sealed record Routine(
        string Oid,
        string Name,
        string IdentityArguments,
        string Signature,
        string Definition,
        string Owner,
        string Comment,
        string Kind);

    private readonly IDbSession _session;
    private readonly bool _create;
    private readonly bool _procedure;
    private readonly string _schema;
    private readonly string _name;
    private readonly Action<string>? _openInConsole;

    private readonly TextBox _nameBox = new();
    private readonly TextBlock _nameLabel = new()
    {
        Text = "名称",
        FontSize = 12,
        Foreground = Palette.Muted,
        VerticalAlignment = VerticalAlignment.Center,
    };
    private readonly ComboBox _signature = new();
    private readonly ComboBox _owner = new();
    private readonly TextBox _comment = new();
    private readonly TextEditor _source = new();
    private readonly TextBlock _error = new();
    private readonly Button _ok = new();
    private readonly TextBlock _headerTitle = new();
    private readonly TextBlock _signatureLabel = new();

    private IReadOnlyList<Routine> _routines = Array.Empty<Routine>();
    private Routine? _current;
    private string _originalOwner = string.Empty;
    private string _originalComment = string.Empty;
    private string _originalSource = string.Empty;
    private bool _loading;
    private bool _busy;

    private RoutineEditorWindow(
        IDbSession session,
        bool create,
        bool procedure,
        string schema,
        string name,
        Action<string>? openInConsole)
    {
        _session = session;
        _create = create;
        _procedure = procedure;
        _schema = string.IsNullOrWhiteSpace(schema) ? "public" : schema;
        _name = name;
        _openInConsole = openInConsole;

        Title = create ? (procedure ? "新建过程" : "新建函数") : (procedure ? "修改过程" : "修改函数");
        Width = 920;
        Height = 700;
        MinWidth = 820;
        MinHeight = 600;
        CanResize = true;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        ConfigureText(_nameBox);
        _nameBox.Text = name;
        _nameBox.IsVisible = create;
        _nameLabel.IsVisible = create;
        _nameBox.TextChanged += (_, _) =>
        {
            if (!_loading && _create)
            {
                UpdateCreateSource();
            }
        };

        _signatureLabel.Text = procedure ? "过程" : "函数";
        _signatureLabel.FontSize = 12;
        _signatureLabel.Foreground = Palette.Muted;
        _signatureLabel.VerticalAlignment = VerticalAlignment.Center;
        _signatureLabel.IsVisible = !create;

        _signature.FontSize = 12;
        _signature.Height = 28;
        _signature.IsVisible = !create;
        _signature.SelectionChanged += (_, _) =>
        {
            if (!_loading && _signature.SelectedItem is string selected)
            {
                var match = _routines.FirstOrDefault(routine => routine.Signature.Equals(selected, StringComparison.Ordinal));
                if (match is not null)
                {
                    LoadRoutine(match);
                }
            }
        };

        _owner.FontSize = 12;
        _owner.Height = 28;
        _owner.IsEditable = true;
        _owner.SelectionChanged += (_, _) => { };
        _owner.LostFocus += (_, _) => { };

        ConfigureText(_comment);

        _source.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _source.FontSize = 12;
        _source.Background = Palette.Surface;
        _source.Foreground = Palette.Code;
        _source.Padding = new Thickness(8, 6, 8, 6);
        _source.ShowLineNumbers = true;
        EditorGutterStyle.Attach(_source);
        _source.TextChanged += (_, _) =>
        {
            if (!_loading)
            {
                _error.IsVisible = false;
            }
        };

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
        ClientSize = new Size(920, 700);
        KeyDown += OnKeyDown;
    }

    public static async Task<bool> ShowCreateAsync(
        Window owner,
        IDbSession session,
        string schema,
        bool procedure,
        Action<string>? openInConsole = null)
    {
        var window = new RoutineEditorWindow(session, true, procedure, schema, string.Empty, openInConsole);
        await window.InitializeAsync();
        return await window.ShowDialog<bool>(owner);
    }

    public static async Task<bool> ShowModifyAsync(
        Window owner,
        IDbSession session,
        string schema,
        string name,
        bool procedure,
        Action<string>? openInConsole = null)
    {
        var window = new RoutineEditorWindow(session, false, procedure, schema, name, openInConsole);
        await window.InitializeAsync();
        return await window.ShowDialog<bool>(owner);
    }

    internal static RoutineEditorWindow CreateForDebug(
        IDbSession session,
        bool create,
        bool procedure,
        string schema,
        string name)
        => new(session, create, procedure, schema, name, null);

    internal Task InitializeForDebugAsync() => InitializeAsync();

    internal Task SubmitForDebugAsync() => SubmitAsync();

    private Control BuildContent()
    {
        _headerTitle.FontSize = 15;
        _headerTitle.FontWeight = FontWeight.SemiBold;
        _headerTitle.Text = _create
            ? (_procedure ? "新建过程" : "新建函数")
            : _name;

        var header = new StackPanel
        {
            Margin = new Thickness(16, 12, 16, 8),
            Spacing = 2,
            Children =
            {
                _headerTitle,
                new TextBlock
                {
                    Text = _schema + (_procedure ? " 中的过程" : " 中的函数"),
                    FontSize = 11,
                    Foreground = Palette.Muted,
                },
            },
        };

        var fields = new AvaloniaGrid
        {
            ColumnDefinitions = new ColumnDefinitions("96,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
            RowSpacing = 6,
        };
        AddField(fields, 0, _nameLabel, _nameBox);
        AddField(fields, 1, _signatureLabel, _signature);
        AddField(fields, 2, "所有者", _owner);

        var commentRow = new AvaloniaGrid
        {
            ColumnDefinitions = new ColumnDefinitions("96,*"),
            Children =
            {
                new TextBlock
                {
                    Text = "注释",
                    FontSize = 12,
                    Foreground = Palette.Muted,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 6, 0, 0),
                },
                _comment,
            },
        };
        AvaloniaGrid.SetColumn(_comment, 1);

        var top = new StackPanel
        {
            Spacing = 8,
            Margin = new Thickness(16, 0, 16, 8),
            Children =
            {
                fields,
                commentRow,
                new TextBlock
                {
                    Text = "源码",
                    FontSize = 11,
                    Foreground = Palette.Muted,
                },
            },
        };

        _source.Margin = new Thickness(16, 0, 16, 12);
        var root = new AvaloniaGrid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
            Children =
            {
                header,
                top,
                _source,
            },
        };
        AvaloniaGrid.SetRow(header, 0);
        AvaloniaGrid.SetRow(top, 1);
        AvaloniaGrid.SetRow(_source, 2);
        return root;
    }

    private static void AddField(AvaloniaGrid grid, int row, string label, Control control) =>
        AddField(grid, row, new TextBlock
        {
            Text = label,
            FontSize = 12,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
        }, control);

    private static void AddField(AvaloniaGrid grid, int row, TextBlock label, Control control)
    {
        label.VerticalAlignment = VerticalAlignment.Center;
        AvaloniaGrid.SetRow(label, row);
        AvaloniaGrid.SetColumn(label, 0);
        AvaloniaGrid.SetRow(control, row);
        AvaloniaGrid.SetColumn(control, 1);
        grid.Children.Add(label);
        grid.Children.Add(control);
    }

    private Control BuildFooter()
    {
        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 88 };
        cancel.Click += (_, _) => Close(false);

        var console = new Button { Content = "在控制台打开", MinWidth = 112 };
        console.Click += (_, _) =>
        {
            var text = string.Join(Environment.NewLine + Environment.NewLine, BuildStatements());
            if (text.Length > 0)
            {
                _openInConsole?.Invoke(text);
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
            var owners = await _session.ExecuteAsync(
                "select rolname from pg_roles order by rolname",
                CancellationToken.None);
            _owner.ItemsSource = owners.Rows
                .Select(static row => row[0]?.ToString() ?? string.Empty)
                .Where(static name => name.Length > 0)
                .ToArray();
        }
        catch (ProviderException)
        {
            // 没有权限读角色列表时仍允许手工输入所有者。
        }

        if (_create)
        {
            try
            {
                var user = await _session.ExecuteAsync("select current_user", CancellationToken.None);
                if (user.Rows.Count > 0)
                {
                    _originalOwner = Text(user.Rows[0][0]);
                    _owner.Text = _originalOwner;
                }
            }
            catch (ProviderException)
            {
                // 取不到当前用户时仍允许手工填写所有者。
            }

            UpdateCreateSource();
            _nameBox.Focus();
            return;
        }

        try
        {
            var result = await _session.ExecuteWithParametersAsync(
                """
                select p.oid::text,
                       p.proname,
                       pg_get_function_identity_arguments(p.oid),
                       p.proname || '(' || pg_get_function_identity_arguments(p.oid) || ')',
                       pg_get_functiondef(p.oid),
                       pg_get_userbyid(p.proowner),
                       coalesce(obj_description(p.oid, 'pg_proc'), ''),
                       case p.prokind when 'p' then 'procedure' else 'function' end
                from pg_proc p
                join pg_namespace n on n.oid = p.pronamespace
                where n.nspname = @p1 and p.proname = @p2
                order by pg_get_function_identity_arguments(p.oid)
                """,
                new object?[] { _schema, _name },
                SqlParameterStyle.Named,
                CancellationToken.None);

            if (result.Rows.Count == 0)
            {
                ShowError("函数不存在或无权查看：" + _schema + "." + _name);
                _ok.IsEnabled = false;
                return;
            }

            _routines = result.Rows
                .Select(row => new Routine(
                    Text(row[0]),
                    Text(row[1]),
                    Text(row[2]),
                    Text(row[3]),
                    Text(row[4]),
                    Text(row[5]),
                    Text(row[6]),
                    Text(row[7])))
                .ToArray();

            _loading = true;
            _signature.ItemsSource = _routines.Select(static routine => routine.Signature).ToArray();
            _signature.SelectedIndex = 0;
            _loading = false;
            LoadRoutine(_routines[0]);
        }
        catch (Exception ex)
        {
            ShowError("读取函数失败：" + ex.Message);
            _ok.IsEnabled = false;
        }
    }

    private void LoadRoutine(Routine routine)
    {
        _current = routine;
        _loading = true;
        _source.Text = routine.Definition;
        _originalSource = routine.Definition;
        _originalOwner = routine.Owner;
        _originalComment = routine.Comment;
        _owner.SelectedItem = routine.Owner;
        _owner.Text = routine.Owner;
        _comment.Text = routine.Comment;
        _headerTitle.Text = routine.Signature;
        _loading = false;
        _error.IsVisible = false;
        _ok.IsEnabled = true;
    }

    private void UpdateCreateSource()
    {
        var name = (_nameBox.Text ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            name = _procedure ? "new_procedure" : "new_function";
        }

        _loading = true;
        _source.Text = _procedure
            ? "create or replace procedure " + QName(_schema, name) + "(/* 参数 */)\n"
              + "language plpgsql\n"
              + "as $$\n"
              + "begin\n"
              + "    -- 过程体\n"
              + "end;\n"
              + "$$;\n"
            : "create or replace function " + QName(_schema, name) + "(/* 参数 */)\n"
              + "returns void\n"
              + "language plpgsql\n"
              + "as $$\n"
              + "begin\n"
              + "    -- 函数体\n"
              + "    return;\n"
              + "end;\n"
              + "$$;\n";
        _loading = false;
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
            ShowError("源码不能为空");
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
                // 不支持显式事务的 provider 逐条执行。
            }

            try
            {
                foreach (var statement in statements)
                {
                    await _session.ExecuteAsync(statement, CancellationToken.None);
                }

                if (_create)
                {
                    await ApplyCreateMetadataAsync();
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

    private async Task ApplyCreateMetadataAsync()
    {
        var owner = (_owner.Text ?? string.Empty).Trim();
        var comment = (_comment.Text ?? string.Empty).Trim();
        if (owner.Length == 0 && comment.Length == 0)
        {
            return;
        }

        var name = (_nameBox.Text ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            return;
        }

        var result = await _session.ExecuteWithParametersAsync(
            """
            select pg_get_function_identity_arguments(p.oid)
            from pg_proc p
            join pg_namespace n on n.oid = p.pronamespace
            where n.nspname = @p1 and p.proname = @p2
            order by p.oid desc
            limit 1
            """,
            new object?[] { _schema, name },
            SqlParameterStyle.Named,
            CancellationToken.None);
        if (result.Rows.Count == 0)
        {
            return;
        }

        var target = QName(_schema, name) + "(" + Text(result.Rows[0][0]) + ")";
        if (owner.Length > 0 && !owner.Equals(_originalOwner, StringComparison.Ordinal))
        {
            await _session.ExecuteAsync(
                "alter " + RoutineKeyword + " " + target + " owner to " + Quote(owner) + ";",
                CancellationToken.None);
        }

        if (comment.Length > 0)
        {
            await _session.ExecuteAsync(
                "comment on " + RoutineKeyword + " " + target + " is " + Literal(comment) + ";",
                CancellationToken.None);
        }
    }

    private List<string> BuildStatements()
    {
        var statements = new List<string>();
        var source = (_source.Text ?? string.Empty).Trim();
        if (source.Length == 0)
        {
            return statements;
        }

        if (_create && string.IsNullOrWhiteSpace(_nameBox.Text))
        {
            ShowError("名称不能为空");
            return statements;
        }

        statements.Add(source);
        if (_current is null)
        {
            return statements;
        }

        var target = QName(_schema, _current.Name) + "(" + _current.IdentityArguments + ")";
        var owner = (_owner.Text ?? string.Empty).Trim();
        if (owner.Length > 0 && !owner.Equals(_originalOwner, StringComparison.Ordinal))
        {
            statements.Add(
                "alter " + RoutineKeyword + " " + target + " owner to " + Quote(owner) + ";");
        }

        var comment = (_comment.Text ?? string.Empty).Trim();
        if (!comment.Equals(_originalComment, StringComparison.Ordinal))
        {
            statements.Add(
                "comment on " + RoutineKeyword + " " + target + " is " + Literal(comment) + ";");
        }

        return statements;
    }

    private string RoutineKeyword => _procedure ? "procedure" : "function";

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
