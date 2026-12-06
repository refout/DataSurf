using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit;
using DataSurf.Abstractions;
using AvaloniaGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop.Schema;

internal sealed class DatabaseDraft
{
    public string Name { get; set; } = string.Empty;

    public string OriginalName { get; set; } = string.Empty;

    public string Comment { get; set; } = string.Empty;

    public string OriginalComment { get; set; } = string.Empty;

    public string Owner { get; set; } = string.Empty;

    public string OriginalOwner { get; set; } = string.Empty;

    public string Tablespace { get; set; } = string.Empty;

    public string OriginalTablespace { get; set; } = string.Empty;

    public bool Template { get; set; }

    public bool OriginalTemplate { get; set; }

    public bool AllowConnections { get; set; } = true;

    public bool OriginalAllowConnections { get; set; } = true;

    public List<GrantDraft> Grants { get; } = new();
}

internal sealed class GrantDraft
{
    public string Grantee { get; set; } = string.Empty;

    public string Privileges { get; set; } = "CONNECT";

    public string OriginalPrivileges { get; set; } = string.Empty;
}

/// <summary>
/// DataGrip 的 Create / Modify Database 对话框。界面和对象编辑分开：
/// 这是一个纯属性对话框，没有表结构树，字段顺序与 DataGrip 的数据库页一致。
/// </summary>
internal sealed class DatabaseEditorWindow : Window
{
    private static readonly string[] AllowedPrivileges =
    {
        "CONNECT", "CREATE", "TEMPORARY", "TEMP", "ALL", "ALL PRIVILEGES",
    };

    private readonly IDbSession _session;
    private readonly bool _create;
    private readonly string _provider;
    private readonly DatabaseDraft _draft = new();
    private readonly Action<string>? _openInConsole;

    private readonly ComboBox _owner = new();
    private readonly ComboBox _tablespace = new();
    private readonly TextBox _name = new();
    private readonly TextBox _comment = new();
    private readonly CheckBox _template = new();
    private readonly CheckBox _allowConnections = new();
    private readonly StackPanel _grants = new();
    private readonly TextEditor _preview = new();
    private readonly SqlLineColorizer _colorizer = new();
    private readonly TextBlock _error = new();
    private readonly Button _ok = new();
    private AvaloniaGrid _body = null!;
    private GridSplitter _splitter = null!;
    private Border _previewPanel = null!;

    private bool _busy;
    private bool _previewVisible = true;
    private bool _loaded;

    private DatabaseEditorWindow(
        IDbSession session,
        bool create,
        string database,
        Action<string>? openInConsole)
    {
        _session = session;
        _create = create;
        _provider = session.Descriptor.Id;
        _openInConsole = openInConsole;
        _draft.Name = database;
        _draft.OriginalName = database;

        Title = create ? "新建数据库" : "修改数据库";
        Width = 760;
        Height = 610;
        MinWidth = 760;
        MinHeight = 610;
        CanResize = true;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _name.FontSize = 12;
        _name.Height = 28;
        _name.MinHeight = 28;
        _name.Padding = new Thickness(6, 0, 6, 0);
        _name.TextChanged += (_, _) =>
        {
            _draft.Name = _name.Text ?? string.Empty;
            UpdatePreview();
        };

        _comment.FontSize = 12;
        _comment.Height = 52;
        _comment.MinHeight = 52;
        _comment.Padding = new Thickness(6, 4, 6, 4);
        _comment.AcceptsReturn = true;
        _comment.TextWrapping = TextWrapping.Wrap;
        _comment.VerticalContentAlignment = VerticalAlignment.Top;
        _comment.TextChanged += (_, _) =>
        {
            _draft.Comment = _comment.Text ?? string.Empty;
            UpdatePreview();
        };

        _template.Content = "Template";
        _template.FontSize = 12;
        _template.IsCheckedChanged += (_, _) =>
        {
            _draft.Template = _template.IsChecked == true;
            UpdatePreview();
        };
        _allowConnections.Content = "Allow Connections";
        _allowConnections.FontSize = 12;
        _allowConnections.IsChecked = true;
        _allowConnections.IsCheckedChanged += (_, _) =>
        {
            _draft.AllowConnections = _allowConnections.IsChecked != false;
            UpdatePreview();
        };

        _owner.FontSize = 12;
        _owner.Height = 28;
        _owner.MinHeight = 28;
        _owner.IsEditable = true;
        _owner.SelectionChanged += (_, _) => SetOwner(_owner.SelectedItem as string ?? _owner.Text);
        _owner.LostFocus += (_, _) => SetOwner(_owner.Text);

        _tablespace.FontSize = 12;
        _tablespace.Height = 28;
        _tablespace.MinHeight = 28;
        _tablespace.IsEditable = true;
        _tablespace.SelectionChanged += (_, _) => SetTablespace(_tablespace.SelectedItem as string ?? _tablespace.Text);
        _tablespace.LostFocus += (_, _) => SetTablespace(_tablespace.Text);

        _preview.IsReadOnly = true;
        _preview.ShowLineNumbers = false;
        _preview.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _preview.FontSize = 12;
        _preview.Background = Palette.SurfaceAlt;
        _preview.Foreground = Palette.Code;
        _preview.Padding = new Thickness(8, 6, 8, 6);
        _preview.TextArea.TextView.LineTransformers.Add(_colorizer);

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
        KeyDown += OnKeyDown;
    }

    /// <summary>打开新建数据库对话框，返回用户是否确认提交。</summary>
    /// <param name="owner">所属窗口。</param>
    /// <param name="session">当前会话。</param>
    /// <param name="openInConsole">确认后把 DDL 送回控制台的回调，可为空。</param>
    /// <returns>确认提交为 <see langword="true"/>，取消为 <see langword="false"/>。</returns>
    public static async Task<bool> ShowCreateAsync(
        Window owner,
        IDbSession session,
        Action<string>? openInConsole = null)
    {
        var window = new DatabaseEditorWindow(session, true, string.Empty, openInConsole);
        await window.InitializeAsync();
        return await window.ShowDialog<bool>(owner);
    }

    /// <summary>打开编辑既有数据库对话框，返回用户是否确认提交。</summary>
    /// <param name="owner">所属窗口。</param>
    /// <param name="session">当前会话。</param>
    /// <param name="database">要编辑的数据库名。</param>
    /// <param name="openInConsole">确认后把 DDL 送回控制台的回调，可为空。</param>
    /// <returns>确认提交为 <see langword="true"/>，取消为 <see langword="false"/>。</returns>
    public static async Task<bool> ShowModifyAsync(
        Window owner,
        IDbSession session,
        string database,
        Action<string>? openInConsole = null)
    {
        var window = new DatabaseEditorWindow(session, false, database, openInConsole);
        await window.InitializeAsync();
        return await window.ShowDialog<bool>(owner);
    }

    internal static async Task<DatabaseEditorWindow> CreateForDebugAsync(
        IDbSession session,
        bool create,
        string database)
    {
        var window = new DatabaseEditorWindow(session, create, database, null);
        await window.InitializeAsync();
        return window;
    }

    internal void SeedSampleForDebug()
    {
        _name.Text = "sales_archive";
        _comment.Text = "销售归档库";
        _template.IsChecked = false;
        _allowConnections.IsChecked = true;
    }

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
                Content = Icons.View("chevron-right", 14, Palette.Muted),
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

    private async Task InitializeAsync()
    {
        try
        {
            await LoadRolesAsync();
            await LoadTablespacesAsync();
            if (_provider.Equals("postgres", StringComparison.OrdinalIgnoreCase))
            {
                if (_create)
                {
                    var current = await _session.ExecuteAsync("select current_user", CancellationToken.None);
                    if (current.Rows.Count > 0)
                    {
                        SetOwner(Convert.ToString(current.Rows[0][0]) ?? string.Empty);
                    }
                }
                else
                {
                    await LoadDatabaseAsync();
                    await LoadGrantsAsync();
                }
            }

            _name.Text = _draft.Name;
            _comment.Text = _draft.Comment;
            _template.IsChecked = _draft.Template;
            _allowConnections.IsChecked = _draft.AllowConnections;
            _owner.Text = _draft.Owner;
            _owner.SelectedItem = string.IsNullOrWhiteSpace(_draft.Owner) ? null : _draft.Owner;
            _tablespace.Text = _draft.Tablespace;
            _tablespace.SelectedItem = string.IsNullOrWhiteSpace(_draft.Tablespace) ? null : _draft.Tablespace;
            _loaded = true;
            RebuildGrants();
            UpdatePreview();
            if (_create)
            {
                _name.Focus();
            }
        }
        catch (Exception ex)
        {
            _error.Text = "读取数据库属性失败：" + ex.Message;
            _error.IsVisible = true;
            _ok.IsEnabled = false;
        }
    }

    private async Task LoadRolesAsync()
    {
        var roles = new List<string>();
        try
        {
            var result = await _session.ExecuteAsync(
                "select rolname from pg_roles order by rolname",
                CancellationToken.None);
            roles.AddRange(result.Rows
                .Select(row => Convert.ToString(row[0]))
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => name!));
        }
        catch (Exception)
        {
            // 非 PostgreSQL 也没有这个对话框要用的字段；保持空列表，仍允许手输。
        }

        _owner.ItemsSource = roles;
    }

    private async Task LoadTablespacesAsync()
    {
        var tablespaces = new List<string>();
        try
        {
            var result = await _session.ExecuteAsync(
                "select spcname from pg_tablespace order by spcname",
                CancellationToken.None);
            tablespaces.AddRange(result.Rows
                .Select(row => Convert.ToString(row[0]))
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => name!));
        }
        catch (Exception)
        {
            // 非 PostgreSQL 也没有这个对话框要用的字段；保持空列表，仍允许手输。
        }

        _tablespace.ItemsSource = tablespaces;
    }

    private async Task LoadDatabaseAsync()
    {
        var sql = "select d.datname, shobj_description(d.oid, 'pg_database'), "
                  + "pg_get_userbyid(d.datdba), d.datistemplate, d.datallowconn, "
                  + "coalesce(ts.spcname, '') "
                  + "from pg_database d left join pg_tablespace ts on ts.oid = d.dattablespace "
                  + "where d.datname = " + TableDdlBuilder.Literal(_draft.OriginalName);
        var result = await _session.ExecuteAsync(sql, CancellationToken.None);
        if (result.Rows.Count == 0)
        {
            throw new InvalidOperationException("找不到数据库 " + _draft.OriginalName);
        }

        var row = result.Rows[0];
        _draft.Name = Convert.ToString(row[0]) ?? _draft.OriginalName;
        _draft.OriginalName = _draft.Name;
        _draft.Comment = row[1] is DBNull ? string.Empty : Convert.ToString(row[1]) ?? string.Empty;
        _draft.OriginalComment = _draft.Comment;
        _draft.Owner = row[2] is DBNull ? string.Empty : Convert.ToString(row[2]) ?? string.Empty;
        _draft.OriginalOwner = _draft.Owner;
        _draft.Template = row[3] is not DBNull && Convert.ToBoolean(row[3]);
        _draft.OriginalTemplate = _draft.Template;
        _draft.AllowConnections = row[4] is DBNull || Convert.ToBoolean(row[4]);
        _draft.OriginalAllowConnections = _draft.AllowConnections;
        _draft.Tablespace = row[5] is DBNull ? string.Empty : Convert.ToString(row[5]) ?? string.Empty;
        _draft.OriginalTablespace = _draft.Tablespace;
    }

    private async Task LoadGrantsAsync()
    {
        _draft.Grants.Clear();
        var sql = "select pg_get_userbyid(a.grantee), "
                  + "string_agg(a.privilege_type, ', ' order by a.privilege_type) "
                  + "from pg_database d cross join lateral aclexplode(d.datacl) a "
                  + "where d.datname = " + TableDdlBuilder.Literal(_draft.OriginalName)
                  + " and a.grantee <> 0 group by 1 order by 1";
        try
        {
            var result = await _session.ExecuteAsync(sql, CancellationToken.None);
            foreach (var row in result.Rows)
            {
                _draft.Grants.Add(new GrantDraft
                {
                    Grantee = Convert.ToString(row[0]) ?? string.Empty,
                    Privileges = Convert.ToString(row[1]) ?? string.Empty,
                    OriginalPrivileges = Convert.ToString(row[1]) ?? string.Empty,
                });
            }
        }
        catch (Exception)
        {
            // 没有 ACL 权限时不让整个对话框打不开。
        }
    }

    private void SetOwner(string? value)
    {
        _draft.Owner = value?.Trim() ?? string.Empty;
        UpdatePreview();
    }

    private void SetTablespace(string? value)
    {
        _draft.Tablespace = value?.Trim() ?? string.Empty;
        UpdatePreview();
    }

    private void RebuildGrants()
    {
        _grants.Children.Clear();
        if (_draft.Grants.Count == 0)
        {
            _grants.Children.Add(new TextBlock
            {
                Text = "Nothing to show",
                FontSize = 12,
                Foreground = Palette.Faint,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 36, 0, 0),
            });
            return;
        }

        var roles = (_owner.ItemsSource as IEnumerable<string>)?.ToArray() ?? Array.Empty<string>();
        for (var i = 0; i < _draft.Grants.Count; i++)
        {
            var index = i;
            var grant = _draft.Grants[index];
            var row = new AvaloniaGrid
            {
                ColumnDefinitions = new ColumnDefinitions("220,*"),
                Height = 28,
                Margin = new Thickness(2, 0, 2, 1),
            };
            var grantee = new ComboBox
            {
                ItemsSource = roles,
                SelectedItem = string.IsNullOrWhiteSpace(grant.Grantee) ? null : grant.Grantee,
                IsEditable = true,
                Text = grant.Grantee,
                FontSize = 12,
                Height = 26,
                MinHeight = 26,
                Margin = new Thickness(0, 1, 0, 1),
            };
            grantee.SelectionChanged += (_, _) =>
            {
                grant.Grantee = grantee.SelectedItem as string ?? grantee.Text ?? string.Empty;
                UpdatePreview();
            };
            grantee.LostFocus += (_, _) =>
            {
                grant.Grantee = grantee.Text ?? string.Empty;
                UpdatePreview();
            };

            var privileges = new TextBox
            {
                Text = grant.Privileges,
                FontSize = 12,
                Height = 26,
                MinHeight = 26,
                Padding = new Thickness(6, 0, 6, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            privileges.TextChanged += (_, _) =>
            {
                grant.Privileges = privileges.Text ?? string.Empty;
                UpdatePreview();
            };

            row.Children.Add(grantee);
            row.Children.Add(privileges);
            AvaloniaGrid.SetColumn(privileges, 1);
            _grants.Children.Add(row);
        }
    }

    private void AddGrant()
    {
        var grantee = (_owner.ItemsSource as IEnumerable<string>)?.FirstOrDefault() ?? string.Empty;
        _draft.Grants.Add(new GrantDraft { Grantee = grantee, Privileges = "CONNECT" });
        RebuildGrants();
        UpdatePreview();
    }

    private void RemoveGrant()
    {
        if (_draft.Grants.Count > 0)
        {
            _draft.Grants.RemoveAt(_draft.Grants.Count - 1);
            RebuildGrants();
            UpdatePreview();
        }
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

            _colorizer.Refresh(text);
            _preview.TextArea.Caret.Offset = 0;
            _preview.TextArea.TextView.Redraw();
        }
        catch (Exception ex)
        {
            var text = "-- " + ex.Message;
            _preview.Document.Text = text;
            _colorizer.Refresh(text);
            _preview.TextArea.TextView.Redraw();
        }
    }

    private IReadOnlyList<string> BuildStatements()
    {
        var statements = new List<string>();
        var name = _draft.Name.Trim();
        if (name.Length == 0)
        {
            return statements;
        }

        var currentName = name;
        if (_create)
        {
            var options = new List<string>();
            if (!string.IsNullOrWhiteSpace(_draft.Owner))
            {
                options.Add("owner " + TableDdlBuilder.Quote(_draft.Owner.Trim()));
            }

            if (_draft.Template)
            {
                options.Add("is_template true");
            }

            if (!_draft.AllowConnections)
            {
                options.Add("allow_connections false");
            }

            if (!string.IsNullOrWhiteSpace(_draft.Tablespace))
            {
                options.Add("tablespace " + TableDdlBuilder.Quote(_draft.Tablespace.Trim()));
            }

            var sql = "create database " + TableDdlBuilder.Quote(name);
            if (options.Count > 0)
            {
                sql += "\n    with " + string.Join("\n         ", options);
            }

            statements.Add(sql + ";");
            if (!string.IsNullOrWhiteSpace(_draft.Comment))
            {
                statements.Add("comment on database " + TableDdlBuilder.Quote(name) + " is "
                               + TableDdlBuilder.Literal(_draft.Comment.Trim()) + ";");
            }
        }
        else
        {
            if (!_draft.Name.Equals(_draft.OriginalName, StringComparison.Ordinal))
            {
                statements.Add("alter database " + TableDdlBuilder.Quote(_draft.OriginalName) + " rename to "
                               + TableDdlBuilder.Quote(_draft.Name) + ";");
                currentName = _draft.Name;
            }

            if (!string.IsNullOrWhiteSpace(_draft.Owner)
                && !_draft.Owner.Equals(_draft.OriginalOwner, StringComparison.Ordinal))
            {
                statements.Add("alter database " + TableDdlBuilder.Quote(currentName) + " owner to "
                               + TableDdlBuilder.Quote(_draft.Owner.Trim()) + ";");
            }

            if (_draft.Template != _draft.OriginalTemplate)
            {
                statements.Add("alter database " + TableDdlBuilder.Quote(currentName) + " with is_template "
                               + (_draft.Template ? "true" : "false") + ";");
            }

            if (_draft.AllowConnections != _draft.OriginalAllowConnections)
            {
                statements.Add("alter database " + TableDdlBuilder.Quote(currentName) + " with allow_connections "
                               + (_draft.AllowConnections ? "true" : "false") + ";");
            }

            if (!string.IsNullOrWhiteSpace(_draft.Tablespace)
                && !_draft.Tablespace.Equals(_draft.OriginalTablespace, StringComparison.Ordinal))
            {
                statements.Add("alter database " + TableDdlBuilder.Quote(currentName) + " set tablespace "
                               + TableDdlBuilder.Quote(_draft.Tablespace.Trim()) + ";");
            }

            if (!_draft.Comment.Equals(_draft.OriginalComment, StringComparison.Ordinal))
            {
                statements.Add("comment on database " + TableDdlBuilder.Quote(currentName) + " is "
                               + (string.IsNullOrWhiteSpace(_draft.Comment)
                                   ? "null"
                                   : TableDdlBuilder.Literal(_draft.Comment.Trim())) + ";");
            }
        }

        var current = _draft.Grants.ToDictionary(
            grant => grant.Grantee.Trim(),
            grant => NormalizePrivileges(grant.Privileges),
            StringComparer.OrdinalIgnoreCase);
        if (!_create)
        {
            var original = _draft.Grants
                .Where(grant => grant.OriginalPrivileges.Length > 0)
                .ToDictionary(
                    grant => grant.Grantee.Trim(),
                    grant => NormalizePrivileges(grant.OriginalPrivileges),
                    StringComparer.OrdinalIgnoreCase);
            foreach (var old in original)
            {
                if (!current.ContainsKey(old.Key))
                {
                    statements.Add("revoke all on database " + TableDdlBuilder.Quote(currentName)
                                   + " from " + TableDdlBuilder.Quote(old.Key) + ";");
                }
            }
        }

        foreach (var grant in current)
        {
            if (string.IsNullOrWhiteSpace(grant.Key) || string.IsNullOrWhiteSpace(grant.Value))
            {
                continue;
            }

            if (!_create
                && _draft.Grants.FirstOrDefault(item =>
                    item.Grantee.Equals(grant.Key, StringComparison.OrdinalIgnoreCase)) is { } existing
                && NormalizePrivileges(existing.OriginalPrivileges)
                    .Equals(grant.Value, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!_create)
            {
                statements.Add("revoke all on database " + TableDdlBuilder.Quote(currentName)
                               + " from " + TableDdlBuilder.Quote(grant.Key) + ";");
            }

            statements.Add("grant " + grant.Value + " on database " + TableDdlBuilder.Quote(currentName)
                           + " to " + TableDdlBuilder.Quote(grant.Key) + ";");
        }

        return statements;
    }

    private static string NormalizePrivileges(string value)
    {
        var parts = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => part.ToUpperInvariant())
            .Where(part => AllowedPrivileges.Contains(part, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return string.Join(", ", parts);
    }

    private string? Validate()
    {
        if (string.IsNullOrWhiteSpace(_draft.Name))
        {
            return "数据库名不能为空";
        }

        foreach (var grant in _draft.Grants)
        {
            if (string.IsNullOrWhiteSpace(grant.Grantee))
            {
                return "授权对象不能为空";
            }

            if (string.IsNullOrWhiteSpace(NormalizePrivileges(grant.Privileges)))
            {
                return "权限只能填 CONNECT、CREATE、TEMPORARY 或 ALL";
            }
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
            ShowError(error);
            return;
        }

        IReadOnlyList<string> statements;
        try
        {
            statements = BuildStatements();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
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
            ShowError("执行失败：" + ex.Message);
        }
        finally
        {
            _busy = false;
            _ok.IsEnabled = true;
        }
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
        else if (e.Key == Key.Enter && (e.KeyModifiers & KeyModifiers.Control) != 0)
        {
            _ = ConfirmAsync();
            e.Handled = true;
        }
    }
}
