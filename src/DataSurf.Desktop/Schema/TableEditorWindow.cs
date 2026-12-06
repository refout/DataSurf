using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit;
using DataSurf.Abstractions;
using DataSurf.Core.Schema;
using AvaloniaGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop.Schema;
/// <summary>
/// DataGrip 的 Create / Modify 对话框。左上是结构树，右上是对象编辑器，底部是 Preview。
/// 新建和修改共用同一套对象模型，预览与 OK 执行的是同一组语句。
/// </summary>
internal sealed class TableEditorWindow : Window
{
    private enum NodeKind
    {
        Table,
        Columns,
        Keys,
        ForeignKeys,
        Indexes,
        Checks,
        Column,
        Key,
        ForeignKey,
        Index,
        Check,
    }

    private sealed record EditorNode(NodeKind Kind, int Index = -1);

    private static readonly string[] PostgresTypes =
    {
        "bigint", "bigserial", "boolean", "bytea", "character varying(255)", "date", "double precision",
        "integer", "json", "jsonb", "numeric(10,2)", "real", "smallint", "text", "time without time zone",
        "timestamp without time zone", "timestamp with time zone", "uuid",
    };

    private static readonly string[] SqliteTypes =
    {
        "integer", "text", "real", "blob", "numeric", "boolean", "date", "datetime", "varchar(255)",
    };

    private static readonly string[] PersistenceOptions = { "PERSISTENT", "UNLOGGED", "TEMPORARY" };

    private static readonly string[] IndexMethods = { "btree", "hash", "gin", "gist", "brin", "spgist" };

    private readonly IDbSession _session;
    private readonly bool _create;
    private readonly bool _readOnly;
    private readonly string _provider;
    private readonly TableDraft _draft;
    private readonly Action<string>? _openInConsole;

    private readonly TreeView _tree = new() { Background = Palette.Surface };
    private readonly ContentControl _editorHost = new();
    private readonly ContentControl _editorGlyph = new();
    private readonly TextBlock _editorTitle = new();
    private readonly TextEditor _preview = new();
    private readonly SqlLineColorizer _previewColorizer = new();
    private readonly TextBlock _error = new();
    private readonly Button _ok = new();
    private readonly Dictionary<EditorNode, TextBlock> _treeLabels = new();
    private readonly List<string> _tableNames = new();
    private readonly Dictionary<string, IReadOnlyList<string>> _targetColumnCache =
        new(StringComparer.OrdinalIgnoreCase);

    private EditorNode _selected = new(NodeKind.Table);
    private bool _suppressSelection;
    private bool _busy;
    private bool _previewVisible = true;
    private bool _loaded;
    private int _editorRevision;
    private string? _loadError;
    private readonly AvaloniaGrid _bodyGrid;
    private readonly GridSplitter _previewSplitter;
    private readonly Border _previewPanel;

    private IReadOnlyList<ColumnInfo> _currentColumns = Array.Empty<ColumnInfo>();
    private IReadOnlyList<IndexInfo> _currentIndexes = Array.Empty<IndexInfo>();
    private IReadOnlyList<(string Name, bool Primary, IReadOnlyList<string> Columns)> _currentKeys =
        Array.Empty<(string Name, bool Primary, IReadOnlyList<string> Columns)>();
    private IReadOnlyList<ForeignKeyInfo> _currentForeignKeys = Array.Empty<ForeignKeyInfo>();
    private IReadOnlyList<CheckDraft> _currentChecks = Array.Empty<CheckDraft>();
    private string _fingerprint = string.Empty;

    private TableEditorWindow(
        IDbSession session,
        bool create,
        string schema,
        string table,
        Action<string>? openInConsole)
    {
        _session = session;
        _create = create;
        _readOnly = session.ReadOnly;
        _provider = session.Descriptor.Id;
        _openInConsole = openInConsole;
        _draft = new TableDraft
        {
            Schema = string.IsNullOrWhiteSpace(schema) ? "public" : schema,
            OriginalSchema = string.IsNullOrWhiteSpace(schema) ? "public" : schema,
            Name = table,
            OriginalName = table,
        };

        Title = create ? "新建表" : "修改表";
        Width = 920;
        Height = 690;
        MinWidth = 820;
        MinHeight = 560;
        CanResize = true;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _tree.Width = 214;
        _tree.BorderThickness = new Thickness(0, 0, 1, 0);
        _tree.BorderBrush = Palette.Border;
        _tree.Padding = new Thickness(2, 6, 2, 6);
        _tree.SelectionChanged += OnTreeSelectionChanged;

        _editorHost.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _editorHost.VerticalContentAlignment = VerticalAlignment.Top;
        _editorHost.Margin = new Thickness(14, 10, 12, 10);

        _preview.IsReadOnly = true;
        _preview.ShowLineNumbers = false;
        _preview.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _preview.FontSize = 12;
        _preview.Background = Palette.SurfaceAlt;
        _preview.Foreground = Palette.Code;
        _preview.Padding = new Thickness(8, 6, 8, 6);
        _preview.TextArea.TextView.LineTransformers.Add(_previewColorizer);
        _preview.TextArea.TextView.CurrentLineBackground = Palette.SurfaceAlt;
        _preview.TextArea.TextView.CurrentLineBorder = new Pen(Brushes.Transparent, 0);

        _error.FontSize = 11;
        _error.Foreground = Palette.Error;
        _error.VerticalAlignment = VerticalAlignment.Center;
        _error.TextWrapping = TextWrapping.Wrap;
        _error.Margin = new Thickness(12, 0, 12, 0);
        _error.IsVisible = false;

        var root = new DockPanel { Background = Palette.Background };
        root.Children.Add(BuildFooter());

        _bodyGrid = new AvaloniaGrid
        {
            RowDefinitions = new RowDefinitions("*,4,190"),
            Margin = new Thickness(0),
        };
        var body = new AvaloniaGrid
        {
            ColumnDefinitions = new ColumnDefinitions("214,*"),
            Background = Palette.Surface,
        };
        var left = new DockPanel { LastChildFill = true };
        var toolbar = BuildToolbar();
        DockPanel.SetDock(toolbar, Dock.Top);
        left.Children.Add(toolbar);
        left.Children.Add(_tree);
        body.Children.Add(left);
        body.Children.Add(BuildEditorFrame());
        _bodyGrid.Children.Add(body);
        AvaloniaGrid.SetRow(body, 0);

        _previewSplitter = new GridSplitter
        {
            Height = 4,
            Background = Palette.Border,
            ResizeDirection = GridResizeDirection.Rows,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        _bodyGrid.Children.Add(_previewSplitter);
        AvaloniaGrid.SetRow(_previewSplitter, 1);

        _previewPanel = BuildPreviewPanel();
        _bodyGrid.Children.Add(_previewPanel);
        AvaloniaGrid.SetRow(_previewPanel, 2);

        root.Children.Add(_bodyGrid);

        Content = root;
        KeyDown += OnKeyDown;
        Opened += (_, _) => Focus();
    }

    public static async Task<bool> ShowCreateAsync(
        Window owner,
        IDbSession session,
        string schema,
        Action<string>? openInConsole = null)
    {
        var window = new TableEditorWindow(session, true, schema, string.Empty, openInConsole);
        await window.InitializeAsync();
        return await window.ShowDialog<bool>(owner);
    }

    public static async Task<bool> ShowModifyAsync(
        Window owner,
        IDbSession session,
        string schema,
        string table,
        Action<string>? openInConsole = null)
    {
        var window = new TableEditorWindow(session, false, schema, table, openInConsole);
        await window.InitializeAsync();
        return await window.ShowDialog<bool>(owner);
    }

    internal static async Task<TableEditorWindow> CreateForDebugAsync(
        IDbSession session,
        bool create,
        string schema,
        string table)
    {
        var window = new TableEditorWindow(session, create, schema, table, null);
        await window.InitializeAsync();
        return window;
    }

    internal void SeedSampleForDebug()
    {
        _draft.Name = "users";
        _draft.Comment = "应用用户";
        _draft.Columns.Clear();
        foreach (var (name, type, nullable) in new[]
                 {
                     ("id", "integer", false),
                     ("name", "text", false),
                     ("email", "text", true),
                     ("status", "text", true),
                     ("created_at", "timestamp without time zone", true),
                 })
        {
            _draft.Columns.Add(new ColumnDraft
            {
                Name = name,
                DataType = type,
                NotNull = !nullable,
                DefaultExpression = name == "status" ? "'active'" : string.Empty,
                IdentityKind = name == "id" ? "BY DEFAULT" : string.Empty,
            });
        }

        _draft.Keys.Add(new KeyDraft { Name = "pk_users", Primary = true, Columns = { "id" } });
        _draft.Indexes.Add(new IndexDraft { Name = "idx_users_email", Unique = true, Columns = { "email" } });
        _draft.Checks.Add(new CheckDraft { Name = "ck_users_status", Expression = "status in ('active', 'blocked')" });
        _selected = new EditorNode(NodeKind.Column, 1);
        RefreshTree(_selected);
        RefreshEditor();
        UpdatePreview();
    }

    private Control BuildEditorFrame()
    {
        _editorTitle.FontSize = 13;
        _editorTitle.FontWeight = FontWeight.SemiBold;
        _editorTitle.Foreground = Palette.Success;
        _editorTitle.VerticalAlignment = VerticalAlignment.Center;
        _editorTitle.TextTrimming = TextTrimming.CharacterEllipsis;

        var headerText = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        headerText.Children.Add(_editorGlyph);
        headerText.Children.Add(_editorTitle);

        var header = new Border
        {
            Height = 38,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(14, 0, 12, 0),
            Child = headerText,
        };

        var stack = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(header, Dock.Top);
        stack.Children.Add(header);
        stack.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Content = _editorHost,
        });

        var frame = new Border
        {
            Background = Palette.Surface,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Child = stack,
        };
        AvaloniaGrid.SetColumn(frame, 1);
        return frame;
    }

    private Control BuildToolbar()
    {
        var add = new Button
        {
            Classes = { "icon" },
            Content = IconWithCorner("plus", "chevron-down", Palette.Text, 7),
            Flyout = new MenuFlyout
            {
                Items =
                {
                    AddItem("列", NodeKind.Column),
                    AddItem("键", NodeKind.Key),
                    AddItem("索引", NodeKind.Index),
                    AddItem("外键", NodeKind.ForeignKey),
                    AddItem("检查", NodeKind.Check),
                },
            },
        };
        ToolTip.SetTip(add, "添加对象");

        var remove = IconButton("minus", "删除", () => RemoveSelected());
        var up = IconButton("chevron-up", "上移", () => MoveSelected(-1));
        var down = IconButton("chevron-down", "下移", () => MoveSelected(1));
        var duplicate = IconButton("file-text", "复制", () => DuplicateSelected());

        var toolbar = new Border
        {
            Height = 34,
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 2,
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Children = { add, remove, up, down, duplicate },
            },
        };
        return toolbar;
    }

    private MenuItem AddItem(string header, NodeKind kind)
    {
        var item = new MenuItem { Header = header, Icon = Icons.View("plus", 13, Palette.Muted) };
        item.Click += (_, _) => AddObject(kind);
        return item;
    }

    private Button IconButton(string icon, string tip, Action click)
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.View(icon, 14, Palette.Text),
        };
        ToolTip.SetTip(button, tip);
        button.Click += (_, _) => click();
        return button;
    }

    private static Control IconWithCorner(string icon, string corner, IBrush brush, double cornerSize)
    {
        var panel = new AvaloniaGrid { Width = 16, Height = 16 };
        var main = Icons.View(icon, 14, brush);
        var chevron = Icons.View(corner, cornerSize, brush);
        main.HorizontalAlignment = HorizontalAlignment.Left;
        main.VerticalAlignment = VerticalAlignment.Top;
        chevron.HorizontalAlignment = HorizontalAlignment.Right;
        chevron.VerticalAlignment = VerticalAlignment.Bottom;
        panel.Children.Add(main);
        panel.Children.Add(chevron);
        return panel;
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
            Spacing = 0,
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
        ToolTip.SetTip(toggle, "折叠/展开预览");
        toggle.Click += (_, _) =>
        {
            _previewVisible = !_previewVisible;
            _bodyGrid.RowDefinitions[2].Height = _previewVisible ? new GridLength(190) : new GridLength(0);
            _previewSplitter.IsVisible = _previewVisible;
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

    private async Task InitializeAsync()
    {
        try
        {
            if (_create)
            {
                await LoadTableNamesAsync();
                _loaded = true;
                RefreshTree();
                RefreshEditor();
                UpdatePreview();
                UpdateTitleState();
                return;
            }

            _currentColumns = await _session.GetColumnsAsync(_draft.OriginalSchema, _draft.OriginalName, CancellationToken.None);
            _currentIndexes = await _session.GetIndexesAsync(_draft.OriginalSchema, _draft.OriginalName, CancellationToken.None);
            _currentForeignKeys = await _session.GetForeignKeysAsync(_draft.OriginalSchema, _draft.OriginalName, CancellationToken.None);
            var constraints = await LoadConstraintsAsync();
            _currentKeys = constraints.Keys;
            _currentChecks = constraints.Checks;
            var properties = await LoadTablePropertiesAsync();
            _draft.Comment = properties.Comment;
            _draft.OriginalComment = properties.Comment;
            _draft.Owner = properties.Owner;
            _draft.OriginalOwner = properties.Owner;
            _draft.Persistence = properties.Persistence;
            _draft.Tablespace = properties.Tablespace;
            _draft.OriginalTablespace = properties.Tablespace;
            foreach (var column in _currentColumns)
            {
                _draft.Columns.Add(new ColumnDraft
                {
                    OriginalName = column.Name,
                    Name = column.Name,
                    DataType = column.TypeName,
                    NotNull = !column.Nullable,
                    OriginalNotNull = !column.Nullable,
                    DefaultExpression = column.DefaultValue ?? string.Empty,
                    OriginalDefaultExpression = column.DefaultValue ?? string.Empty,
                    IdentityKind = column.IsIdentity ? "BY DEFAULT" : string.Empty,
                    OriginalIdentityKind = column.IsIdentity ? "BY DEFAULT" : string.Empty,
                    Comment = column.Comment ?? string.Empty,
                    OriginalComment = column.Comment ?? string.Empty,
                    IsExisting = true,
                });
            }

            foreach (var key in _currentKeys)
            {
                _draft.Keys.Add(new KeyDraft
                {
                    OriginalName = key.Name,
                    Name = key.Name,
                    Primary = key.Primary,
                    OriginalPrimary = key.Primary,
                    IsExisting = true,
                });
                _draft.Keys[^1].Columns.AddRange(key.Columns);
            }

            var keyNames = _currentKeys.Select(key => key.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var index in _currentIndexes.Where(index => !index.IsPrimary && !keyNames.Contains(index.Name)))
            {
                var draft = new IndexDraft
                {
                    OriginalName = index.Name,
                    Name = index.Name,
                    Unique = index.IsUnique,
                    IsExisting = true,
                };
                draft.Columns.AddRange(index.Columns);
                _draft.Indexes.Add(draft);
            }

            foreach (var group in _currentForeignKeys.GroupBy(key => key.Name, StringComparer.OrdinalIgnoreCase))
            {
                var first = group.First();
                var draft = new ForeignKeyDraft
                {
                    OriginalName = first.Name,
                    Name = first.Name,
                    RefSchema = first.RefContainer,
                    RefTable = first.RefTable,
                    IsExisting = true,
                };
                foreach (var row in group)
                {
                    draft.Pairs.Add(new ForeignKeyColumnPair(row.Column, row.RefColumn));
                }

                _draft.ForeignKeys.Add(draft);
            }

            foreach (var check in _currentChecks)
            {
                _draft.Checks.Add(new CheckDraft
                {
                    OriginalName = check.Name,
                    Name = check.Name,
                    Expression = check.Expression,
                    Comment = check.Comment,
                    IsExisting = true,
                });
            }

            await LoadTableNamesAsync();
            foreach (var foreignKey in _draft.ForeignKeys)
            {
                await GetTargetColumnsAsync(foreignKey.RefSchema, foreignKey.RefTable);
            }

            _fingerprint = Fingerprint(_currentColumns, _currentIndexes, _currentForeignKeys);
            _loaded = true;
            RefreshTree();
            RefreshEditor();
            UpdatePreview();
            UpdateTitleState();
        }
        catch (Exception ex)
        {
            _loadError = ex.Message;
            _loaded = false;
            _error.Text = "读取结构失败：" + ex.Message;
            _error.IsVisible = true;
            _ok.IsEnabled = false;
            RefreshTree();
            RefreshEditor();
        }
    }

    private void UpdateTitleState()
    {
        if (_readOnly)
        {
            _ok.IsEnabled = false;
            _error.Text = "当前连接是只读的，不能执行结构变更";
            _error.IsVisible = true;
        }
    }

    private async Task LoadTableNamesAsync()
    {
        _tableNames.Clear();
        try
        {
            var objects = await _session.GetObjectsAsync(_draft.Schema, CancellationToken.None);
            foreach (var item in objects
                         .Where(item => item.Kind.Equals("table", StringComparison.OrdinalIgnoreCase)
                                        || item.Kind.Equals("view", StringComparison.OrdinalIgnoreCase))
                         .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase))
            {
                _tableNames.Add(item.Schema + "." + item.Name);
            }
        }
        catch (Exception)
        {
            // 对象列表只是外键目标的下拉候选；拿不到时仍允许手输目标表。
        }
    }

    private async Task<((string Name, bool Primary, IReadOnlyList<string> Columns)[] Keys, CheckDraft[] Checks)>
        LoadConstraintsAsync()
    {
        if (!_provider.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            var keys = _currentIndexes
                .Where(index => index.IsPrimary)
                .Select(index => (index.Name, true, index.Columns))
                .ToArray();
            return (keys, Array.Empty<CheckDraft>());
        }

        var keysResult = new List<(string Name, bool Primary, IReadOnlyList<string> Columns)>();
        var checks = new List<CheckDraft>();
        var relation = TableDdlBuilder.Literal(
            TableDdlBuilder.Quote(_draft.OriginalSchema) + "." + TableDdlBuilder.Quote(_draft.OriginalName));
        var keysSql = $"""
            select con.conname, con.contype, att.attname
            from pg_constraint con
            join lateral unnest(con.conkey) with ordinality as k(attnum, ord) on true
            join pg_attribute att on att.attrelid = con.conrelid and att.attnum = k.attnum
            where con.conrelid = {relation}::regclass
              and con.contype in ('p', 'u')
            order by con.contype, con.conname, k.ord
            """;
        var keyRows = await _session.ExecuteAsync(keysSql, CancellationToken.None);
        foreach (var group in keyRows.Rows.GroupBy(row => Convert.ToString(row[0]) ?? string.Empty))
        {
            var columns = group.Select(row => Convert.ToString(row[2]) ?? string.Empty)
                .Where(name => name.Length > 0)
                .ToArray();
            var primary = group.Any(row => string.Equals(Convert.ToString(row[1]), "p", StringComparison.OrdinalIgnoreCase));
            keysResult.Add((group.Key, primary, columns));
        }

        var checksSql = $"""
            select con.conname, pg_get_constraintdef(con.oid)
            from pg_constraint con
            where con.conrelid = {relation}::regclass and con.contype = 'c'
            order by con.conname
            """;
        var checkRows = await _session.ExecuteAsync(checksSql, CancellationToken.None);
        foreach (var row in checkRows.Rows)
        {
            var name = Convert.ToString(row[0]) ?? string.Empty;
            var definition = Convert.ToString(row[1]) ?? string.Empty;
            var expression = definition.Trim();
            if (expression.StartsWith("CHECK", StringComparison.OrdinalIgnoreCase))
            {
                var open = expression.IndexOf('(');
                if (open >= 0 && expression.EndsWith(')'))
                {
                    expression = expression[(open + 1)..^1].Trim();
                }
            }

            checks.Add(new CheckDraft
            {
                OriginalName = name,
                Name = name,
                Expression = expression,
                IsExisting = true,
            });
        }

        return (keysResult.ToArray(), checks.ToArray());
    }

    private async Task<(string Comment, string Owner, string Persistence, string Tablespace)>
        LoadTablePropertiesAsync()
    {
        if (!_provider.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            return (string.Empty, string.Empty, "PERSISTENT", string.Empty);
        }

        var relation = TableDdlBuilder.Literal(
            TableDdlBuilder.Quote(_draft.OriginalSchema) + "." + TableDdlBuilder.Quote(_draft.OriginalName));
        var sql = $"""
            select obj_description(c.oid, 'pg_class'),
                   pg_get_userbyid(c.relowner),
                   c.relpersistence,
                   ts.spcname
            from pg_class c
            join pg_namespace n on n.oid = c.relnamespace
            left join pg_tablespace ts on ts.oid = c.reltablespace
            where n.nspname = {TableDdlBuilder.Literal(_draft.OriginalSchema)}
              and c.relname = {TableDdlBuilder.Literal(_draft.OriginalName)}
            """;
        try
        {
            var result = await _session.ExecuteAsync(sql, CancellationToken.None);
            if (result.Rows.Count == 0)
            {
                return (string.Empty, string.Empty, "PERSISTENT", string.Empty);
            }

            var row = result.Rows[0];
            var persistence = Convert.ToString(row[2]) switch
            {
                "u" => "UNLOGGED",
                "t" => "TEMPORARY",
                _ => "PERSISTENT",
            };
            return (
                row[0] is DBNull ? string.Empty : Convert.ToString(row[0]) ?? string.Empty,
                row[1] is DBNull ? string.Empty : Convert.ToString(row[1]) ?? string.Empty,
                persistence,
                row[3] is DBNull ? string.Empty : Convert.ToString(row[3]) ?? string.Empty);
        }
        catch (Exception)
        {
            return (string.Empty, string.Empty, "PERSISTENT", string.Empty);
        }
    }

    private void RefreshTree(EditorNode? select = null)
    {
        _suppressSelection = true;
        _treeLabels.Clear();
        _tree.Items.Clear();

        var root = MakeNode(
            new EditorNode(NodeKind.Table),
            string.IsNullOrWhiteSpace(_draft.Name) ? "(未命名)" : _draft.Name,
            "table",
            Palette.TextStrong,
            bold: true,
            tip: "表");
        root.IsExpanded = true;
        _tree.Items.Add(root);

        AddCategory(root, NodeKind.Columns, "columns", "列", _draft.Columns.Count);
        foreach (var item in _draft.Columns.Select((column, index) => (column, index)))
        {
            AddChild(root, NodeKind.Column, item.index, item.column.Name, "column",
                item.column.DataType, Palette.Identifier);
        }

        AddCategory(root, NodeKind.Keys, "key", "键", _draft.Keys.Count);
        foreach (var item in _draft.Keys.Select((key, index) => (key, index)))
        {
            AddChild(root, NodeKind.Key, item.index, item.key.Name, "key",
                item.key.Primary ? "PRIMARY KEY" : "UNIQUE", Palette.Warning);
        }

        AddCategory(root, NodeKind.ForeignKeys, "link", "外键", _draft.ForeignKeys.Count);
        foreach (var item in _draft.ForeignKeys.Select((key, index) => (key, index)))
        {
            AddChild(root, NodeKind.ForeignKey, item.index, item.key.Name, "link",
                item.key.RefTable, Palette.Identifier);
        }

        AddCategory(root, NodeKind.Indexes, "index", "索引", _draft.Indexes.Count);
        foreach (var item in _draft.Indexes.Select((index, itemIndex) => (index, itemIndex)))
        {
            AddChild(root, NodeKind.Index, item.itemIndex, item.index.Name, "index",
                item.index.Unique ? "UNIQUE" : string.Empty, Palette.Muted);
        }

        AddCategory(root, NodeKind.Checks, "check", "检查", _draft.Checks.Count);
        foreach (var item in _draft.Checks.Select((check, index) => (check, index)))
        {
            AddChild(root, NodeKind.Check, item.index, item.check.Name, "check",
                string.Empty, Palette.Run);
        }

        var target = select ?? _selected;
        var node = FindNode(root, target);
        if (node is not null)
        {
            node.IsSelected = true;
            node.BringIntoView();
        }
        else
        {
            root.IsSelected = true;
        }

        _suppressSelection = false;
    }

    private void AddCategory(TreeViewItem parent, NodeKind kind, string icon, string label, int count)
    {
        var node = MakeNode(new EditorNode(kind), label, icon, Palette.Text, count: count,
            tip: label + " · " + count);
        node.IsExpanded = true;
        parent.Items.Add(node);
    }

    private void AddChild(
        TreeViewItem parent,
        NodeKind kind,
        int index,
        string name,
        string icon,
        string detail,
        IBrush brush)
    {
        var node = MakeNode(new EditorNode(kind, index), string.IsNullOrWhiteSpace(name) ? "(未命名)" : name,
            icon, brush, detail: detail);
        // 分类节点的 Index 固定 -1，子节点按真实索引定位；把子节点放进对应分类下。
        var category = FindCategory(parent, kind);
        (category ?? parent).Items.Add(node);
    }

    private static TreeViewItem? FindCategory(TreeViewItem root, NodeKind childKind)
    {
        var categoryKind = childKind switch
        {
            NodeKind.Column => NodeKind.Columns,
            NodeKind.Key => NodeKind.Keys,
            NodeKind.ForeignKey => NodeKind.ForeignKeys,
            NodeKind.Index => NodeKind.Indexes,
            NodeKind.Check => NodeKind.Checks,
            _ => NodeKind.Table,
        };
        return root.Items.OfType<TreeViewItem>()
            .FirstOrDefault(item => item.Tag is EditorNode node && node.Kind == categoryKind);
    }

    private TreeViewItem MakeNode(
        EditorNode tag,
        string text,
        string icon,
        IBrush color,
        bool bold = false,
        string? detail = null,
        int? count = null,
        string? tip = null)
    {
        var label = new TextBlock
        {
            Text = text,
            FontSize = 12,
            FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
            Foreground = color,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        _treeLabels[tag] = label;

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            VerticalAlignment = VerticalAlignment.Center,
        };
        header.Children.Add(Icons.View(icon, 14, color));
        header.Children.Add(label);
        if (!string.IsNullOrWhiteSpace(detail))
        {
            header.Children.Add(new TextBlock
            {
                Text = detail,
                FontSize = 11,
                Foreground = Palette.Faint,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(3, 0, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
        }

        if (count is not null)
        {
            header.Children.Add(new TextBlock
            {
                Text = count.Value.ToString(),
                FontSize = 11,
                Foreground = Palette.Faint,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        var item = new TreeViewItem
        {
            Header = header,
            Tag = tag,
        };
        if (!string.IsNullOrWhiteSpace(tip))
        {
            ToolTip.SetTip(item, tip);
        }

        return item;
    }

    private static TreeViewItem? FindNode(TreeViewItem root, EditorNode target)
    {
        if (root.Tag is EditorNode node && node == target)
        {
            return root;
        }

        foreach (var child in root.Items.OfType<TreeViewItem>())
        {
            var found = FindNode(child, target);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    private void OnTreeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelection)
        {
            return;
        }

        if (_tree.SelectedItem is not TreeViewItem { Tag: EditorNode node } item)
        {
            return;
        }

        if (node.Kind is NodeKind.Columns or NodeKind.Keys or NodeKind.ForeignKeys or NodeKind.Indexes or NodeKind.Checks)
        {
            if (item.Items.Count > 0)
            {
                var first = item.Items.OfType<TreeViewItem>().FirstOrDefault();
                if (first is not null)
                {
                    first.IsSelected = true;
                    return;
                }
            }
        }

        _selected = node;
        RefreshEditor();
    }

    private void UpdateEditorHeader()
    {
        var (icon, text) = _selected.Kind switch
        {
            NodeKind.Column => ("column", _draft.Columns.ElementAtOrDefault(_selected.Index)?.Name),
            NodeKind.Key => ("key", _draft.Keys.ElementAtOrDefault(_selected.Index)?.Name),
            NodeKind.ForeignKey => ("link", _draft.ForeignKeys.ElementAtOrDefault(_selected.Index)?.Name),
            NodeKind.Index => ("index", _draft.Indexes.ElementAtOrDefault(_selected.Index)?.Name),
            NodeKind.Check => ("check", _draft.Checks.ElementAtOrDefault(_selected.Index)?.Name),
            NodeKind.Columns => ("folder", "columns"),
            NodeKind.Keys => ("folder", "keys"),
            NodeKind.ForeignKeys => ("folder", "foreign keys"),
            NodeKind.Indexes => ("folder", "indexes"),
            NodeKind.Checks => ("folder", "checks"),
            _ => ("table", string.IsNullOrWhiteSpace(_draft.Name) ? "(未命名)" : _draft.Name),
        };
        _editorGlyph.Content = Icons.View(icon, 16, Palette.Identifier);
        _editorTitle.Text = text ?? string.Empty;
    }

    private void RefreshEditor()
    {
        _editorRevision++;
        UpdateEditorHeader();
        _editorHost.Content = _selected.Kind switch
        {
            NodeKind.Table => BuildTableEditor(),
            NodeKind.Column => BuildColumnEditor(_selected.Index),
            NodeKind.Key => BuildKeyEditor(_selected.Index),
            NodeKind.ForeignKey => BuildForeignKeyEditor(_selected.Index),
            NodeKind.Index => BuildIndexEditor(_selected.Index),
            NodeKind.Check => BuildCheckEditor(_selected.Index),
            _ => BuildEmptyCategory(_selected.Kind),
        };
    }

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

    private ComboBox ColumnCombo(IEnumerable<string> items, string value, Action<string> changed)
    {
        var combo = new ComboBox
        {
            ItemsSource = items.ToArray(),
            SelectedItem = value,
            IsEditable = true,
            Text = value,
            MinHeight = 26,
            Height = 26,
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var revision = _editorRevision;
        combo.SelectionChanged += (_, _) =>
        {
            if (revision != _editorRevision)
            {
                return;
            }

            if (combo.SelectedItem is string selected)
            {
                changed(selected);
                UpdatePreview();
            }
        };
        combo.LostFocus += (_, _) =>
        {
            if (revision == _editorRevision
                && !string.IsNullOrEmpty(combo.Text)
                && !string.Equals(combo.Text, value, StringComparison.Ordinal))
            {
                changed(combo.Text!);
                UpdatePreview();
            }
        };
        return combo;
    }

    private Control BuildEmptyCategory(NodeKind kind)
    {
        var label = kind switch
        {
            NodeKind.Columns => "列",
            NodeKind.Keys => "键",
            NodeKind.ForeignKeys => "外键",
            NodeKind.Indexes => "索引",
            NodeKind.Checks => "检查",
            _ => "对象",
        };
        var button = new Button
        {
            Content = "添加" + label,
            MinWidth = 90,
            Height = 28,
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        button.Click += (_, _) => AddObject(kind switch
        {
            NodeKind.Columns => NodeKind.Column,
            NodeKind.Keys => NodeKind.Key,
            NodeKind.ForeignKeys => NodeKind.ForeignKey,
            NodeKind.Indexes => NodeKind.Index,
            NodeKind.Checks => NodeKind.Check,
            _ => NodeKind.Column,
        });
        return new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new TextBlock
                {
                    Text = "没有" + label,
                    FontSize = 12,
                    Foreground = Palette.Muted,
                },
                button,
            },
        };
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

    private static AvaloniaGrid FormGrid(int rows)
    {
        var definitions = new RowDefinitions();
        for (var i = 0; i < rows; i++)
        {
            definitions.Add(new RowDefinition(GridLength.Auto));
        }

        return new AvaloniaGrid
        {
            ColumnDefinitions = new ColumnDefinitions("112,*"),
            RowDefinitions = definitions,
        };
    }

    private void AddText(
        AvaloniaGrid grid,
        int row,
        string label,
        string value,
        Action<string> changed,
        bool multiline = false)
    {
        var box = new TextBox
        {
            Text = value,
            MinHeight = multiline ? 52 : 28,
            Height = multiline ? 52 : 28,
            FontSize = 12,
            Padding = new Thickness(6, 0, 6, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
            AcceptsReturn = multiline,
            TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var revision = _editorRevision;
        box.TextChanged += (_, _) =>
        {
            if (revision != _editorRevision)
            {
                return;
            }

            changed(box.Text ?? string.Empty);
            UpdatePreview();
        };
        AddControl(grid, row, label, box);
    }

    private void AddCombo(
        AvaloniaGrid grid,
        int row,
        string label,
        string value,
        IReadOnlyList<string> items,
        Action<string> changed)
    {
        AddControl(grid, row, label, AddInlineCombo(value, items, changed));
    }

    private ComboBox AddInlineCombo(string value, IReadOnlyList<string> items, Action<string> changed)
    {
        var combo = new ComboBox
        {
            ItemsSource = items,
            SelectedItem = string.IsNullOrEmpty(value) ? null : value,
            IsEditable = true,
            Text = value,
            MinHeight = 28,
            Height = 28,
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var revision = _editorRevision;
        combo.SelectionChanged += (_, _) =>
        {
            if (revision != _editorRevision)
            {
                return;
            }

            if (combo.SelectedItem is string selected)
            {
                changed(selected);
                UpdatePreview();
            }
        };
        combo.LostFocus += (_, _) =>
        {
            if (revision == _editorRevision
                && !string.IsNullOrEmpty(combo.Text)
                && !string.Equals(combo.Text, value, StringComparison.Ordinal))
            {
                changed(combo.Text!);
                UpdatePreview();
            }
        };
        return combo;
    }

    private void AddCheck(
        AvaloniaGrid grid,
        int row,
        string label,
        string content,
        bool value,
        Action<bool> changed)
    {
        var check = new CheckBox
        {
            Content = content,
            IsChecked = value,
            FontSize = 12,
            MinHeight = 28,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var revision = _editorRevision;
        check.IsCheckedChanged += (_, _) =>
        {
            if (revision != _editorRevision)
            {
                return;
            }

            changed(check.IsChecked == true);
            UpdatePreview();
        };
        AddControl(grid, row, label, check);
    }

    private static void AddControl(AvaloniaGrid grid, int row, string label, Control control)
    {
        var labelBlock = new TextBlock
        {
            Text = label,
            FontSize = 13,
            Foreground = Palette.Text,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 6),
        };
        grid.Children.Add(labelBlock);
        AvaloniaGrid.SetColumn(labelBlock, 0);
        AvaloniaGrid.SetRow(labelBlock, row);
        control.Margin = new Thickness(control.Margin.Left, control.Margin.Top, control.Margin.Right, 6);
        grid.Children.Add(control);
        AvaloniaGrid.SetColumn(control, 1);
        AvaloniaGrid.SetRow(control, row);
    }

    private void UpdateTreeLabel(EditorNode node)
    {
        if (node.Kind == NodeKind.Table)
        {
            _editorTitle.Text = string.IsNullOrWhiteSpace(_draft.Name) ? "(未命名)" : _draft.Name;
        }
        else if (node.Kind == NodeKind.Column
                 && ReferenceEquals(_selected, node)
                 && _draft.Columns.ElementAtOrDefault(node.Index) is { } editedColumn)
        {
            _editorTitle.Text = editedColumn.Name;
        }

        if (!_treeLabels.TryGetValue(node, out var label))
        {
            return;
        }

        var text = node.Kind switch
        {
            NodeKind.Table => _draft.Name,
            NodeKind.Column => _draft.Columns.ElementAtOrDefault(node.Index)?.Name,
            NodeKind.Key => _draft.Keys.ElementAtOrDefault(node.Index)?.Name,
            NodeKind.ForeignKey => _draft.ForeignKeys.ElementAtOrDefault(node.Index)?.Name,
            NodeKind.Index => _draft.Indexes.ElementAtOrDefault(node.Index)?.Name,
            NodeKind.Check => _draft.Checks.ElementAtOrDefault(node.Index)?.Name,
            _ => null,
        };
        if (!string.IsNullOrWhiteSpace(text))
        {
            label.Text = text;
        }
    }

    private void AddObject(NodeKind kind)
    {
        switch (kind)
        {
            case NodeKind.Column:
                {
                    var name = UniqueName(_draft.Columns.Select(column => column.Name), "column");
                    _draft.Columns.Add(new ColumnDraft { Name = name, DataType = "bigint" });
                    RefreshTree(new EditorNode(NodeKind.Column, _draft.Columns.Count - 1));
                    break;
                }
            case NodeKind.Key:
                {
                    var name = UniqueName(_draft.Keys.Select(key => key.Name), _draft.Name + "_pkey");
                    var primary = !_draft.Keys.Any(key => key.Primary);
                    var key = new KeyDraft { Name = name, Primary = primary };
                    if (_draft.Columns.Count > 0)
                    {
                        key.Columns.Add(_draft.Columns[0].Name);
                    }

                    _draft.Keys.Add(key);
                    RefreshTree(new EditorNode(NodeKind.Key, _draft.Keys.Count - 1));
                    break;
                }
            case NodeKind.Index:
                {
                    var name = UniqueName(_draft.Indexes.Select(index => index.Name), _draft.Name + "_idx");
                    var index = new IndexDraft { Name = name };
                    if (_draft.Columns.Count > 0)
                    {
                        index.Columns.Add(_draft.Columns[0].Name);
                    }

                    _draft.Indexes.Add(index);
                    RefreshTree(new EditorNode(NodeKind.Index, _draft.Indexes.Count - 1));
                    break;
                }
            case NodeKind.ForeignKey:
                {
                    var name = UniqueName(_draft.ForeignKeys.Select(key => key.Name), _draft.Name + "_fkey");
                    var key = new ForeignKeyDraft
                    {
                        Name = name,
                        RefSchema = _draft.Schema,
                        RefTable = FirstTargetTable(),
                    };
                    if (_draft.Columns.Count > 0)
                    {
                        key.Pairs.Add(new ForeignKeyColumnPair(_draft.Columns[0].Name, string.Empty));
                    }

                    _draft.ForeignKeys.Add(key);
                    RefreshTree(new EditorNode(NodeKind.ForeignKey, _draft.ForeignKeys.Count - 1));
                    break;
                }
            case NodeKind.Check:
                {
                    var name = UniqueName(_draft.Checks.Select(check => check.Name), _draft.Name + "_check");
                    _draft.Checks.Add(new CheckDraft { Name = name, Expression = "true" });
                    RefreshTree(new EditorNode(NodeKind.Check, _draft.Checks.Count - 1));
                    break;
                }
        }

        RefreshEditor();
        UpdatePreview();
    }

    private string FirstTargetTable() =>
        _tableNames.FirstOrDefault(name => !name.Equals(_draft.Schema + "." + _draft.Name, StringComparison.OrdinalIgnoreCase))
        ?? _draft.Schema + "." + _draft.Name;

    private static string UniqueName(IEnumerable<string> existing, string wanted)
    {
        var names = existing.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!names.Contains(wanted))
        {
            return wanted;
        }

        for (var i = 2; ; i++)
        {
            var candidate = wanted + i;
            if (!names.Contains(candidate))
            {
                return candidate;
            }
        }
    }

    private void RemoveSelected()
    {
        switch (_selected.Kind)
        {
            case NodeKind.Column when _selected.Index >= 0 && _selected.Index < _draft.Columns.Count:
                _draft.Columns.RemoveAt(_selected.Index);
                _selected = new EditorNode(NodeKind.Columns);
                break;
            case NodeKind.Key when _selected.Index >= 0 && _selected.Index < _draft.Keys.Count:
                _draft.Keys.RemoveAt(_selected.Index);
                _selected = new EditorNode(NodeKind.Keys);
                break;
            case NodeKind.ForeignKey when _selected.Index >= 0 && _selected.Index < _draft.ForeignKeys.Count:
                _draft.ForeignKeys.RemoveAt(_selected.Index);
                _selected = new EditorNode(NodeKind.ForeignKeys);
                break;
            case NodeKind.Index when _selected.Index >= 0 && _selected.Index < _draft.Indexes.Count:
                _draft.Indexes.RemoveAt(_selected.Index);
                _selected = new EditorNode(NodeKind.Indexes);
                break;
            case NodeKind.Check when _selected.Index >= 0 && _selected.Index < _draft.Checks.Count:
                _draft.Checks.RemoveAt(_selected.Index);
                _selected = new EditorNode(NodeKind.Checks);
                break;
            default:
                return;
        }

        RefreshTree();
        RefreshEditor();
        UpdatePreview();
    }

    private void MoveSelected(int delta)
    {
        if (!TryGetList(_selected, out var list) || _selected.Index < 0)
        {
            return;
        }

        var next = _selected.Index + delta;
        if (next < 0 || next >= list.Count)
        {
            return;
        }

        var item = list[_selected.Index];
        list.RemoveAt(_selected.Index);
        list.Insert(next, item);
        _selected = _selected with { Index = next };
        RefreshTree(_selected);
        RefreshEditor();
        UpdatePreview();
    }

    private bool TryGetList(EditorNode node, out System.Collections.IList list)
    {
        switch (node.Kind)
        {
            case NodeKind.Column:
                list = _draft.Columns;
                return true;
            case NodeKind.Key:
                list = _draft.Keys;
                return true;
            case NodeKind.ForeignKey:
                list = _draft.ForeignKeys;
                return true;
            case NodeKind.Index:
                list = _draft.Indexes;
                return true;
            case NodeKind.Check:
                list = _draft.Checks;
                return true;
            default:
                list = Array.Empty<object>();
                return false;
        }
    }

    private void DuplicateSelected()
    {
        switch (_selected.Kind)
        {
            case NodeKind.Column when _selected.Index >= 0 && _selected.Index < _draft.Columns.Count:
                {
                    var source = _draft.Columns[_selected.Index];
                    _draft.Columns.Add(new ColumnDraft
                    {
                        Name = UniqueName(_draft.Columns.Select(column => column.Name), source.Name + "_copy"),
                        DataType = source.DataType,
                        DefaultExpression = source.DefaultExpression,
                        NotNull = source.NotNull,
                        IdentityKind = source.IdentityKind,
                        Comment = source.Comment,
                    });
                    _selected = new EditorNode(NodeKind.Column, _draft.Columns.Count - 1);
                    break;
                }
            case NodeKind.Key when _selected.Index >= 0 && _selected.Index < _draft.Keys.Count:
                {
                    var source = _draft.Keys[_selected.Index];
                    var copy = new KeyDraft
                    {
                        Name = UniqueName(_draft.Keys.Select(key => key.Name), source.Name + "_copy"),
                        Primary = false,
                        Deferrable = source.Deferrable,
                        InitiallyDeferred = source.InitiallyDeferred,
                        Comment = source.Comment,
                    };
                    copy.Columns.AddRange(source.Columns);
                    _draft.Keys.Add(copy);
                    _selected = new EditorNode(NodeKind.Key, _draft.Keys.Count - 1);
                    break;
                }
            case NodeKind.Index when _selected.Index >= 0 && _selected.Index < _draft.Indexes.Count:
                {
                    var source = _draft.Indexes[_selected.Index];
                    var copy = new IndexDraft
                    {
                        Name = UniqueName(_draft.Indexes.Select(index => index.Name), source.Name + "_copy"),
                        Unique = source.Unique,
                        Method = source.Method,
                        Where = source.Where,
                        Comment = source.Comment,
                    };
                    copy.Columns.AddRange(source.Columns);
                    _draft.Indexes.Add(copy);
                    _selected = new EditorNode(NodeKind.Index, _draft.Indexes.Count - 1);
                    break;
                }
            case NodeKind.ForeignKey when _selected.Index >= 0 && _selected.Index < _draft.ForeignKeys.Count:
                {
                    var source = _draft.ForeignKeys[_selected.Index];
                    var copy = new ForeignKeyDraft
                    {
                        Name = UniqueName(_draft.ForeignKeys.Select(key => key.Name), source.Name + "_copy"),
                        RefSchema = source.RefSchema,
                        RefTable = source.RefTable,
                        OnDelete = source.OnDelete,
                        OnUpdate = source.OnUpdate,
                        Comment = source.Comment,
                    };
                    copy.Pairs.AddRange(source.Pairs);
                    _draft.ForeignKeys.Add(copy);
                    _selected = new EditorNode(NodeKind.ForeignKey, _draft.ForeignKeys.Count - 1);
                    break;
                }
            case NodeKind.Check when _selected.Index >= 0 && _selected.Index < _draft.Checks.Count:
                {
                    var source = _draft.Checks[_selected.Index];
                    _draft.Checks.Add(new CheckDraft
                    {
                        Name = UniqueName(_draft.Checks.Select(check => check.Name), source.Name + "_copy"),
                        Expression = source.Expression,
                        Comment = source.Comment,
                    });
                    _selected = new EditorNode(NodeKind.Check, _draft.Checks.Count - 1);
                    break;
                }
            default:
                return;
        }

        RefreshTree(_selected);
        RefreshEditor();
        UpdatePreview();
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
            _preview.TextArea.Caret.Offset = 0;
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
        EnsureGeneratedNames();
        if (_create)
        {
            return TableDdlBuilder.BuildCreate(_draft, _provider);
        }

        return TableDdlBuilder.BuildAlter(
            _draft,
            _currentColumns,
            _currentIndexes,
            _currentKeys,
            _currentForeignKeys,
            _currentChecks,
            _provider);
    }

    private void EnsureGeneratedNames()
    {
        foreach (var key in _draft.Keys.Where(key => string.IsNullOrWhiteSpace(key.Name)))
        {
            key.Name = TableDdlBuilder.AutoName(_draft.Name, key.Columns, key.Primary ? "pkey" : "key");
        }

        foreach (var index in _draft.Indexes.Where(index => string.IsNullOrWhiteSpace(index.Name)))
        {
            index.Name = TableDdlBuilder.AutoName(_draft.Name, index.Columns, "idx");
        }

        foreach (var foreignKey in _draft.ForeignKeys.Where(key => string.IsNullOrWhiteSpace(key.Name)))
        {
            foreignKey.Name = TableDdlBuilder.AutoName(
                _draft.Name,
                foreignKey.Pairs.Select(pair => pair.Column).ToArray(),
                "fkey");
        }

        foreach (var check in _draft.Checks.Where(check => string.IsNullOrWhiteSpace(check.Name)))
        {
            check.Name = TableDdlBuilder.AutoName(_draft.Name, Array.Empty<string>(), "check");
        }
    }

    private string? Validate()
    {
        if (!_loaded)
        {
            return _loadError ?? "结构尚未加载";
        }

        if (string.IsNullOrWhiteSpace(_draft.Name))
        {
            return "表名不能为空";
        }

        if (_create && _draft.Columns.Count == 0)
        {
            return "至少添加一列";
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var column in _draft.Columns)
        {
            if (string.IsNullOrWhiteSpace(column.Name))
            {
                return "列名不能为空";
            }

            if (string.IsNullOrWhiteSpace(column.DataType))
            {
                return "列 " + column.Name + " 缺少数据类型";
            }

            if (!names.Add(column.Name))
            {
                return "列名重复：" + column.Name;
            }
        }

        if (_draft.Keys.Count(key => key.Primary) > 1)
        {
            return "只能有一个主键";
        }

        foreach (var key in _draft.Keys)
        {
            if (key.Columns.Count == 0)
            {
                return "键 " + key.Name + " 没有列";
            }

            if (key.Columns.Any(column => !names.Contains(column)))
            {
                return "键 " + key.Name + " 引用了不存在的列";
            }
        }

        foreach (var index in _draft.Indexes)
        {
            if (index.Columns.Count == 0)
            {
                return "索引 " + index.Name + " 没有列";
            }

            if (index.Columns.Any(column => !names.Contains(column)))
            {
                return "索引 " + index.Name + " 引用了不存在的列";
            }
        }

        foreach (var key in _draft.ForeignKeys)
        {
            if (key.Pairs.Count == 0 || string.IsNullOrWhiteSpace(key.RefTable))
            {
                return "外键 " + key.Name + " 没有目标";
            }

            if (key.Pairs.Any(pair => !names.Contains(pair.Column)))
            {
                return "外键 " + key.Name + " 引用了不存在的列";
            }

            if (key.Pairs.Any(pair => string.IsNullOrWhiteSpace(pair.RefColumn)))
            {
                return "外键 " + key.Name + " 缺少目标列";
            }
        }

        foreach (var check in _draft.Checks)
        {
            if (string.IsNullOrWhiteSpace(check.Expression))
            {
                return "检查 " + check.Name + " 缺少表达式";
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

        if (!_create && !await IsStillCurrentAsync())
        {
            ShowError("表结构已被其他会话修改，请关闭后重新打开");
            return;
        }

        _busy = true;
        _ok.IsEnabled = false;
        _error.IsVisible = false;
        try
        {
            await ExecuteStatementsAsync(statements);
            Close(true);
        }
        catch (Exception ex)
        {
            ShowError("执行失败：" + ex.Message);
        }
        finally
        {
            _busy = false;
            _ok.IsEnabled = !_readOnly;
        }
    }

    private async Task ExecuteStatementsAsync(IReadOnlyList<string> statements)
    {
        var began = false;
        try
        {
            await _session.BeginAsync(CancellationToken.None);
            began = true;
        }
        catch (ProviderException)
        {
            // SQLite / 只支持单语句的 provider 没有显式事务时，按顺序执行。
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
    }

    private async Task<bool> IsStillCurrentAsync()
    {
        try
        {
            var columns = await _session.GetColumnsAsync(_draft.OriginalSchema, _draft.OriginalName, CancellationToken.None);
            var indexes = await _session.GetIndexesAsync(_draft.OriginalSchema, _draft.OriginalName, CancellationToken.None);
            var foreignKeys = await _session.GetForeignKeysAsync(
                _draft.OriginalSchema,
                _draft.OriginalName,
                CancellationToken.None);
            return _fingerprint.Equals(Fingerprint(columns, indexes, foreignKeys), StringComparison.Ordinal);
        }
        catch (Exception)
        {
            return true;
        }
    }

    private static string Fingerprint(
        IReadOnlyList<ColumnInfo> columns,
        IReadOnlyList<IndexInfo> indexes,
        IReadOnlyList<ForeignKeyInfo> foreignKeys)
    {
        var text = SchemaDiff.Fingerprint(columns, indexes)
                   + "|" + string.Join(";", foreignKeys
                       .OrderBy(key => key.Name, StringComparer.Ordinal)
                       .ThenBy(key => key.Column, StringComparer.Ordinal)
                       .Select(key => key.Name + ":" + key.Column + ">" + key.RefTable + "." + key.RefColumn));
        return text;
    }

    private void ShowError(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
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
