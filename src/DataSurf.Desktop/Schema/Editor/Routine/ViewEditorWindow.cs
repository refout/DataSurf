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
/// DataGrip 的 Create / Modify View 对话框。视图只有名称、注释、所有者和源文本，
/// 预览与执行共用同一份 SQL。
/// </summary>
internal sealed class ViewEditorWindow : Window
{
    private readonly IDbSession _session;
    private readonly bool _create;
    private readonly string _provider;
    private readonly Action<string>? _openInConsole;
    private readonly string _schema;
    private readonly string _originalName;

    private readonly TextBox _name = new();
    private readonly TextBox _comment = new();
    private readonly ComboBox _owner = new();
    private readonly TextEditor _definition = new();
    private readonly TextEditor _preview = new();
    private readonly SqlLineColorizer _previewColorizer = new();
    private readonly TextBlock _error = new();
    private readonly TextBlock _headerTitle = new();
    private readonly Button _ok = new();
    private AvaloniaGrid _body = null!;
    private GridSplitter _splitter = null!;
    private Border _previewPanel = null!;
    private string _originalOwner = string.Empty;
    private string _originalComment = string.Empty;
    private string _originalDefinition = string.Empty;
    private bool _previewVisible = true;
    private bool _loaded;
    private bool _busy;

    private ViewEditorWindow(
        IDbSession session,
        bool create,
        string schema,
        string view,
        Action<string>? openInConsole)
    {
        _session = session;
        _create = create;
        _provider = session.Descriptor.Id;
        _openInConsole = openInConsole;
        _schema = string.IsNullOrWhiteSpace(schema) ? "public" : schema;
        _originalName = view;

        Title = create ? "新建视图" : "修改视图";
        Width = 900;
        Height = 680;
        MinWidth = 820;
        MinHeight = 600;
        CanResize = true;
        SizeToContent = SizeToContent.Manual;
        Background = Palette.Background;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        ConfigureText(_name, false);
        _name.Text = view;
        _name.TextChanged += (_, _) =>
        {
            _headerTitle.Text = string.IsNullOrWhiteSpace(_name.Text) ? "(未命名)" : _name.Text;
            UpdatePreview();
        };

        ConfigureText(_comment, true);
        _comment.TextChanged += (_, _) => UpdatePreview();
        _owner.FontSize = 12;
        _owner.Height = 28;
        _owner.IsEditable = true;
        _owner.SelectionChanged += (_, _) => UpdatePreview();
        _owner.LostFocus += (_, _) => UpdatePreview();

        _definition.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _definition.FontSize = 12;
        _definition.Background = Palette.Surface;
        _definition.Foreground = Palette.Code;
        _definition.Padding = new Thickness(8, 6, 8, 6);
        _definition.ShowLineNumbers = true;
        EditorGutterStyle.Attach(_definition);
        _definition.TextChanged += (_, _) => UpdatePreview();

        _preview.IsReadOnly = true;
        _preview.ShowLineNumbers = false;
        _preview.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _preview.FontSize = 12;
        _preview.Background = Palette.SurfaceAlt;
        _preview.Foreground = Palette.Code;
        _preview.Padding = new Thickness(8, 6, 8, 6);
        _preview.TextArea.TextView.LineTransformers.Add(_previewColorizer);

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
        ClientSize = new Size(900, 680);
        KeyDown += OnKeyDown;
    }

    public static async Task<bool> ShowCreateAsync(
        Window owner,
        IDbSession session,
        string schema,
        Action<string>? openInConsole = null)
    {
        var window = new ViewEditorWindow(session, true, schema, string.Empty, openInConsole);
        await window.InitializeAsync();
        return await window.ShowDialog<bool>(owner);
    }

    public static async Task<bool> ShowModifyAsync(
        Window owner,
        IDbSession session,
        string schema,
        string view,
        Action<string>? openInConsole = null)
    {
        var window = new ViewEditorWindow(session, false, schema, view, openInConsole);
        await window.InitializeAsync();
        return await window.ShowDialog<bool>(owner);
    }

    internal static async Task<ViewEditorWindow> CreateForDebugAsync(
        IDbSession session,
        bool create,
        string schema,
        string view)
    {
        var window = new ViewEditorWindow(session, create, schema, view, null);
        await window.InitializeAsync();
        return window;
    }

    internal void SeedSampleForDebug()
    {
        _name.Text = "active_users";
        _comment.Text = "活跃用户";
        _definition.Text = "select id, name, email\nfrom users\nwhere status = 'active'";
        _headerTitle.Text = "active_users";
    }

    private static void ConfigureText(TextBox box, bool multiline)
    {
        box.FontSize = 12;
        box.Height = multiline ? 52 : 28;
        box.MinHeight = box.Height;
        box.Padding = new Thickness(6, multiline ? 4 : 0, 6, 4);
        box.VerticalContentAlignment = multiline ? VerticalAlignment.Top : VerticalAlignment.Center;
        box.AcceptsReturn = multiline;
        box.TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap;
    }

    private Control BuildContent()
    {
        _body = new AvaloniaGrid { RowDefinitions = new RowDefinitions("*,4,190") };
        var form = new Border
        {
            Background = Palette.Surface,
            Child = new ScrollViewer
            {
                HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                Content = BuildForm(),
            },
        };
        _body.Children.Add(form);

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
        var grid = new AvaloniaGrid
        {
            ColumnDefinitions = new ColumnDefinitions("112,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,*"),
            Margin = new Thickness(14, 10, 12, 10),
        };

        _headerTitle.FontSize = 13;
        _headerTitle.FontWeight = FontWeight.SemiBold;
        _headerTitle.Foreground = Palette.Success;
        _headerTitle.Margin = new Thickness(0, 0, 0, 6);
        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { Icons.View("view", 16, Palette.Identifier), _headerTitle },
        };
        grid.Children.Add(header);
        AvaloniaGrid.SetRow(header, 0);
        AvaloniaGrid.SetColumn(header, 0);
        AvaloniaGrid.SetColumnSpan(header, 2);

        AddRow(grid, 1, "名称", _name);
        AddRow(grid, 2, "注释", _comment);
        AddRow(grid, 3, "所有者", _owner);
        AddRow(grid, 4, "源文本", new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            MinHeight = 220,
            Child = _definition,
        });
        return grid;
    }

    private static void AddRow(AvaloniaGrid grid, int row, string label, Control control)
    {
        var text = new TextBlock
        {
            Text = label,
            FontSize = 13,
            Foreground = Palette.Text,
            VerticalAlignment = row == 4 ? VerticalAlignment.Top : VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 6),
        };
        grid.Children.Add(text);
        AvaloniaGrid.SetRow(text, row);
        AvaloniaGrid.SetColumn(text, 0);
        control.Margin = new Thickness(0, 0, 0, 6);
        grid.Children.Add(control);
        AvaloniaGrid.SetRow(control, row);
        AvaloniaGrid.SetColumn(control, 1);
    }

    private Border BuildPreviewPanel()
    {
        var header = new DockPanel { Height = 26, Margin = new Thickness(10, 0, 8, 0) };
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
            _body.RowDefinitions[2].Height = _previewVisible ? new GridLength(190) : new GridLength(0);
            _splitter.IsVisible = _previewVisible;
            _previewPanel.IsVisible = _previewVisible;
        };
        header.Children.Add(toggle);

        if (_openInConsole is not null)
        {
            var open = new Button
            {
                Classes = { "icon" },
                Content = Icons.View("chevron-right", Tokens.IconSize, Palette.Muted),
                HorizontalAlignment = HorizontalAlignment.Right,
            };
            ToolTip.SetTip(open, "在查询控制台中打开");
            open.Click += (_, _) =>
            {
                if (_preview.Text is { Length: > 0 } sql)
                {
                    _openInConsole(sql);
                    Close(false);
                }
            };
            DockPanel.SetDock(open, Dock.Right);
            header.Children.Add(open);
        }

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
        cancel.IsCancel = true;

        _ok.Content = "确定";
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
            Child = new DockPanel { LastChildFill = true, Children = { actions, _error } },
        };
        DockPanel.SetDock(footer, Dock.Bottom);
        return footer;
    }

    private async Task InitializeAsync()
    {
        try
        {
            await LoadRolesAsync();
            if (_create && _provider.Equals("postgres", StringComparison.OrdinalIgnoreCase))
            {
                var current = await _session.ExecuteAsync("select current_user", CancellationToken.None);
                if (current.Rows.Count > 0)
                {
                    _owner.Text = Convert.ToString(current.Rows[0][0]) ?? string.Empty;
                }
            }

            if (!_create)
            {
                var definition = await LoadDefinitionAsync();
                _definition.Text = definition;
                _originalDefinition = definition;
                var properties = await LoadPropertiesAsync();
                _comment.Text = properties.Comment;
                _originalComment = properties.Comment;
                _owner.Text = properties.Owner;
                _originalOwner = properties.Owner;
            }

            _headerTitle.Text = string.IsNullOrWhiteSpace(_name.Text) ? "(未命名)" : _name.Text!;
            _loaded = true;
            UpdatePreview();
            if (_create)
            {
                _name.Focus();
            }
        }
        catch (Exception ex)
        {
            _loaded = false;
            _error.Text = "读取视图失败：" + ex.Message;
            _error.IsVisible = true;
            _ok.IsEnabled = false;
        }
    }

    private async Task LoadRolesAsync()
    {
        if (!_provider.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            var result = await _session.ExecuteAsync(
                "select rolname from pg_roles order by rolname",
                CancellationToken.None);
            var roles = result.Rows
                .Select(row => Convert.ToString(row[0]))
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => name!)
                .ToArray();
            _owner.ItemsSource = roles;
        }
        catch (Exception)
        {
            // 所有者只是可选提示，读不到仍允许手输。
        }
    }

    private async Task<string> LoadDefinitionAsync()
    {
        if (_provider.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            var relation = TableDdlBuilder.Literal(
                TableDdlBuilder.Quote(_schema) + "." + TableDdlBuilder.Quote(_originalName));
            var result = await _session.ExecuteAsync(
                "select pg_get_viewdef(" + relation + "::regclass, true)",
                CancellationToken.None);
            if (result.Rows.Count == 0 || result.Rows[0][0] is DBNull)
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "没有读到视图定义");
            }

            return Convert.ToString(result.Rows[0][0]) ?? string.Empty;
        }

        var sql = await _session.GetObjectDefinitionAsync(_schema, _originalName, CancellationToken.None)
                  ?? throw new ProviderException(ProviderErrorKind.Unknown, "没有读到视图定义");
        var match = System.Text.RegularExpressions.Regex.Match(
            sql,
            @"\bas\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return match.Success ? sql[(match.Index + match.Length)..].Trim() : sql.Trim();
    }

    private async Task<(string Comment, string Owner)> LoadPropertiesAsync()
    {
        if (!_provider.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            return (string.Empty, string.Empty);
        }

        var result = await _session.ExecuteAsync(
            "select obj_description(c.oid, 'pg_class'), pg_get_userbyid(c.relowner) "
            + "from pg_class c join pg_namespace n on n.oid = c.relnamespace "
            + "where n.nspname = " + TableDdlBuilder.Literal(_schema)
            + " and c.relname = " + TableDdlBuilder.Literal(_originalName),
            CancellationToken.None);
        if (result.Rows.Count == 0)
        {
            return (string.Empty, string.Empty);
        }

        var row = result.Rows[0];
        return (
            row[0] is DBNull ? string.Empty : Convert.ToString(row[0]) ?? string.Empty,
            row[1] is DBNull ? string.Empty : Convert.ToString(row[1]) ?? string.Empty);
    }

    private void UpdatePreview()
    {
        if (!_loaded)
        {
            return;
        }

        try
        {
            var statements = BuildStatements();
            var text = statements.Count == 0 ? "-- 没有变更" : string.Join("\n\n", statements);
            if (!string.Equals(_preview.Text, text, StringComparison.Ordinal))
            {
                _preview.Document.Text = text;
            }

            _previewColorizer.Refresh(text);
            _preview.TextArea.TextView.Redraw();
        }
        catch (Exception ex)
        {
            var text = "-- " + ex.Message;
            _preview.Document.Text = text;
            _previewColorizer.Refresh(text);
            _preview.TextArea.TextView.Redraw();
        }
    }

    private IReadOnlyList<string> BuildStatements()
    {
        var name = (_name.Text ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            return Array.Empty<string>();
        }

        var body = (_definition.Text ?? string.Empty).Trim().TrimEnd(';').Trim();
        if (body.Length == 0)
        {
            return Array.Empty<string>();
        }

        var comment = (_comment.Text ?? string.Empty).Trim();
        var owner = _owner.Text?.Trim() ?? string.Empty;
        var isPostgres = _provider.Equals("postgres", StringComparison.OrdinalIgnoreCase);
        if (!_create
            && name.Equals(_originalName, StringComparison.Ordinal)
            && body.Equals(_originalDefinition.Trim().TrimEnd(';').Trim(), StringComparison.Ordinal)
            && (!isPostgres || (comment.Equals(_originalComment, StringComparison.Ordinal)
                                && owner.Equals(_originalOwner, StringComparison.Ordinal))))
        {
            return Array.Empty<string>();
        }

        var statements = new List<string>();
        var currentName = name;
        if (!_create && !name.Equals(_originalName, StringComparison.Ordinal))
        {
            if (isPostgres)
            {
                statements.Add("alter view " + Qualify(_schema, _originalName) + " rename to " + Quote(name) + ";");
            }
            else
            {
                statements.Add("drop view if exists " + Qualify(_schema, _originalName) + ";");
            }
        }

        if (isPostgres)
        {
            statements.Add("create or replace view " + Qualify(_schema, currentName) + " as\n" + body + ";");
        }
        else
        {
            if (!_create)
            {
                statements.Add("drop view if exists " + Qualify(_schema, currentName) + ";");
            }

            statements.Add("create view " + Qualify(_schema, currentName) + " as\n" + body + ";");
        }

        if (isPostgres && (!_create || comment.Length > 0))
        {
            if (!comment.Equals(_originalComment, StringComparison.Ordinal))
            {
                statements.Add("comment on view " + Qualify(_schema, currentName) + " is "
                               + (comment.Length == 0 ? "null" : TableDdlBuilder.Literal(comment)) + ";");
            }
        }

        if (isPostgres && owner.Length > 0 && !owner.Equals(_originalOwner, StringComparison.Ordinal))
        {
            statements.Add("alter view " + Qualify(_schema, currentName) + " owner to " + Quote(owner) + ";");
        }

        return statements;
    }

    private string? Validate()
    {
        if (!_loaded)
        {
            return "视图尚未加载";
        }

        if (string.IsNullOrWhiteSpace(_name.Text))
        {
            return "视图名不能为空";
        }

        if (string.IsNullOrWhiteSpace(_definition.Text))
        {
            return "源文本不能为空";
        }

        return null;
    }

    private async Task ConfirmAsync()
    {
        if (_busy)
        {
            return;
        }

        var error = Validate();
        if (error is not null)
        {
            _error.Text = error;
            _error.IsVisible = true;
            return;
        }

        IReadOnlyList<string> statements;
        try
        {
            statements = BuildStatements();
        }
        catch (Exception ex)
        {
            _error.Text = ex.Message;
            _error.IsVisible = true;
            return;
        }

        if (statements.Count == 0)
        {
            Close(true);
            return;
        }

        _busy = true;
        _ok.IsEnabled = false;
        _error.IsVisible = false;
        try
        {
            foreach (var statement in statements)
            {
                await _session.ExecuteAsync(statement, CancellationToken.None);
            }

            Close(true);
        }
        catch (Exception ex)
        {
            _error.Text = "执行失败：" + ex.Message;
            _error.IsVisible = true;
        }
        finally
        {
            _busy = false;
            _ok.IsEnabled = true;
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && (e.KeyModifiers & KeyModifiers.Control) != 0)
        {
            _ = ConfirmAsync();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            Close(false);
            e.Handled = true;
        }
    }

    private static string Qualify(string schema, string name) =>
        Quote(schema) + "." + Quote(name);

    private static string Quote(string identifier) => TableDdlBuilder.Quote(identifier);

    private static string Literal(string value) => TableDdlBuilder.Literal(value);
}
