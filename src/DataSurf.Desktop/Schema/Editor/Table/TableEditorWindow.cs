using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit;
using DataSurf.Abstractions;
using DataSurf.Desktop.Localization;
using AvaloniaGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop.Schema.Editor.Table;
/// <summary>
/// DataGrip 的 Create / Modify 对话框。左上是结构树，右上是对象编辑器，底部是 Preview。
/// 新建和修改共用同一套对象模型，预览与 OK 执行的是同一组语句。
/// </summary>
internal sealed partial class TableEditorWindow : Window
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

        Title = create ? Ui.T("New Table") : Ui.T("Modify Table");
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
        _preview.TextArea.TextView.CurrentLineBackground = Palette.CurrentLineBackground;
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
            CaptureSnapshot();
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
            _error.Text = Ui.T("Load Structure Failed", ex.Message);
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
            _error.Text = Ui.T("ReadOnly Blocked");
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
            _ => ("table", string.IsNullOrWhiteSpace(_draft.Name) ? Ui.T("Untitled") : _draft.Name),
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

    private void UpdateTreeLabel(EditorNode node)
    {
        if (node.Kind == NodeKind.Table)
        {
            _editorTitle.Text = string.IsNullOrWhiteSpace(_draft.Name) ? Ui.T("Untitled") : _draft.Name;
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
