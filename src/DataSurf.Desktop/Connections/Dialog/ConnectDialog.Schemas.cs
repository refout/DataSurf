using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>
/// Schemas 分页：树内勾选要在结构树里加载的架构。批量节点三态联动，展开箭头与勾选框互不触发；
/// 工具条支持刷新、展开/折叠全部与按名称过滤；底部为架构模式与对象筛选器字段。
/// </summary>
internal sealed partial class ConnectDialog
{
    private const string RootAllKey = "__all_databases__";
    private const string RootAllSchemasKey = "__all_schemas__";
    private const string DefaultSchemaKey = "__default_schema__";

    private readonly HashSet<string> _hiddenSchemas;
    private readonly IReadOnlyList<string>? _databases;
    private readonly string? _currentDatabase;
    private readonly Func<string, Task<IReadOnlyList<string>>>? _schemaLoader;
    private IReadOnlyList<string>? _initialSchemas;

    private SchemaNode? _schemaTreeRoot;
    private SchemaNode? _schemaActiveNode;
    private readonly Dictionary<string, SchemaRow> _schemaRows = new(StringComparer.OrdinalIgnoreCase);
    private string _schemaFilter = string.Empty;
    private bool _suppressSchemaEvents;

    private StackPanel? _schemaTreeHost;
    private TextBox? _schemaSearch;
    private TextBlock? _schemaTemplateHint;
    private TextBlock? _schemaTestResult;
    private TextBlock? _schemaDriverVersion;

    private readonly TextBox _schemasPattern = new()
    {
        Text = "0:0",
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };

    private readonly TextBox _objectFilter = new()
    {
        PlaceholderText = "[]",
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };

    private bool SchemasKnown =>
        _initialSchemas is not null || _databases is not null || _schemaLoader is not null;

    private ScrollViewer BuildSchemasPage()
    {
        var toolbar = BuildSchemaToolbar();
        _schemaTreeHost = new StackPanel { Spacing = 0 };
        BuildSchemaTree();
        RenderSchemaTree();

        var patternRow = BuildFilterRow(Ui.T("Schemas Pattern Label"), _schemasPattern);
        var filterRow = BuildFilterRow(Ui.T("Schemas Object Filter Label"), _objectFilter);
        var testRow = BuildSchemaTestRow();

        // 底部条：架构模式 / 对象筛选器两行，内边距 8/12/8/12（schemas.md DataSourceSchemasPanel:179-182）。
        var bottomBar = new Border
        {
            Padding = new Thickness(12, 8, 12, 8),
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new StackPanel { Spacing = 8, Children = { patternRow, filterRow } },
        };

        var panel = new StackPanel { Spacing = 12, Margin = new Thickness(16) };
        panel.Children.Add(toolbar);
        panel.Children.Add(_schemaTreeHost);
        panel.Children.Add(bottomBar);
        panel.Children.Add(testRow);

        return new ScrollViewer
        {
            Content = panel,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
    }

    // ---------------- 工具条 ----------------

    private DockPanel BuildSchemaToolbar()
    {
        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var refresh = BuildToolbarButton("refresh", Ui.T("Refresh"), () => _ = RefreshSchemasAsync());
        var expandAll = BuildToolbarButton("expand-all", Ui.T("Expand All"), () => SetAllExpanded(true));
        var collapseAll = BuildToolbarButton("collapse-all", Ui.T("Collapse All"), () => SetAllExpanded(false));
        left.Children.Add(refresh);
        left.Children.Add(expandAll);
        left.Children.Add(collapseAll);
        left.Children.Add(new Border
        {
            Width = 1,
            Height = 16,
            Background = Palette.Border,
            Margin = new Thickness(8, 0),
        });

        _schemaSearch = new TextBox
        {
            Width = 220,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            PlaceholderText = string.Empty,
        };
        var magnifier = Icons.View("search", 14, Palette.Faint);
        var searchHost = new DockPanel { HorizontalAlignment = HorizontalAlignment.Right, Width = 220 };
        DockPanel.SetDock(magnifier, Dock.Left);
        searchHost.Children.Add(magnifier);
        searchHost.Children.Add(_schemaSearch);
        _schemaSearch.TextChanged += (_, _) =>
        {
            _schemaFilter = _schemaSearch.Text ?? string.Empty;
            RenderSchemaTree();
        };

        var toolbar = new DockPanel();
        DockPanel.SetDock(left, Dock.Left);
        toolbar.Children.Add(left);
        toolbar.Children.Add(searchHost);
        return toolbar;
    }

    private static Button BuildToolbarButton(string icon, string tooltip, Action onClick)
    {
        var button = new Button
        {
            Content = Icons.View(icon, 16, Palette.Muted),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6, 4),
            MinWidth = 32,
            Height = 28,
        };
        ToolTip.SetTip(button, tooltip);
        button.Click += (_, _) => onClick();
        return button;
    }

    // ---------------- 树模型 ----------------

    private enum SchemaNodeKind
    {
        AllDatabases,
        AllSchemas,
        Database,
        DefaultSchema,
        OtherSchemas,
        Leaf,
    }

    private sealed class SchemaNode
    {
        public SchemaNode(string key, string label, SchemaNodeKind kind, SchemaNode? parent)
        {
            Key = key;
            Label = label;
            Kind = kind;
            Parent = parent;
        }

        public string Key { get; }

        public string Label { get; }

        public SchemaNodeKind Kind { get; }

        public SchemaNode? Parent { get; }

        public List<SchemaNode> Children { get; } = new();

        public bool IsExpanded { get; set; } = true;

        public bool IsDefaultDatabase { get; set; }

        public bool? CheckState { get; set; } = true;

        public bool LazyLoaded { get; set; }

        public string? DatabaseName { get; set; }

        public bool IsLeaf => Kind == SchemaNodeKind.Leaf;

        public bool HasChildren => Children.Count > 0;
    }

    private sealed class SchemaRow
    {
        public required Control Row { get; init; }

        public required ToggleButton Arrow { get; init; }

        public required CheckBox Check { get; init; }

        public required SchemaNode Node { get; init; }
    }

    private void BuildSchemaTree()
    {
        _schemaTreeRoot = new SchemaNode(RootAllKey, Ui.T("Schemas All Databases"), SchemaNodeKind.AllDatabases, null);
        _schemaTreeRoot.Children.Add(
            new SchemaNode(RootAllSchemasKey, Ui.T("Schemas All Schemas"), SchemaNodeKind.AllSchemas, _schemaTreeRoot));
        _schemaTreeRoot.Children.Add(
            new SchemaNode(DefaultSchemaKey, Ui.T("Schemas Default Schema"), SchemaNodeKind.DefaultSchema, _schemaTreeRoot));

        foreach (var dbName in ResolveDatabaseNames())
        {
            _schemaTreeRoot.Children.Add(BuildDatabaseNode(dbName));
        }

        RecomputeSubtree(_schemaTreeRoot);
    }

    private IReadOnlyList<string> ResolveDatabaseNames()
    {
        if (_databases is { Count: > 0 })
        {
            return _databases;
        }

        return _currentDatabase is { Length: > 0 } ? new[] { _currentDatabase } : Array.Empty<string>();
    }

    private SchemaNode BuildDatabaseNode(string dbName)
    {
        var isDefault = _currentDatabase is { } current && dbName.Equals(current, StringComparison.OrdinalIgnoreCase);
        var label = isDefault ? dbName + Ui.T("Schemas Default Database Suffix") : dbName;
        var node = new SchemaNode("db:" + dbName, label, SchemaNodeKind.Database, _schemaTreeRoot)
        {
            IsDefaultDatabase = isDefault,
            DatabaseName = dbName,
            IsExpanded = isDefault,
        };

        // 仅默认数据库初始展开并带出「所有架构 / 默认架构 / 其他架构」；其余数据库收起，展开时按需懒加载。
        var schemas = isDefault ? _initialSchemas : null;
        if (isDefault)
        {
            node.Children.Add(new SchemaNode(
                "db:" + dbName + ":all",
                Ui.T("Schemas All Schemas"),
                SchemaNodeKind.AllSchemas,
                node));

            var defaultSchema = schemas?.FirstOrDefault(s => s.Equals("public", StringComparison.OrdinalIgnoreCase))
                ?? schemas?.FirstOrDefault();

            if (defaultSchema is not null)
            {
                var defaultNode = new SchemaNode(
                    "db:" + dbName + ":default",
                    Ui.T("Schemas Default Schema"),
                    SchemaNodeKind.DefaultSchema,
                    node);
                var defaultLeaf = new SchemaNode(defaultSchema, defaultSchema, SchemaNodeKind.Leaf, defaultNode)
                {
                    CheckState = !_hiddenSchemas.Contains(defaultSchema),
                };
                defaultNode.Children.Add(defaultLeaf);
                node.Children.Add(defaultNode);
            }

            var others = schemas?
                .Where(s => !s.Equals(defaultSchema, StringComparison.OrdinalIgnoreCase))
                .ToArray() ?? Array.Empty<string>();
            if (others.Length > 0)
            {
                var otherNode = new SchemaNode(
                    "db:" + dbName + ":other",
                    Ui.T("Schemas Other Schemas"),
                    SchemaNodeKind.OtherSchemas,
                    node)
                {
                    IsExpanded = false,
                };
                foreach (var schema in others)
                {
                    otherNode.Children.Add(new SchemaNode(schema, schema, SchemaNodeKind.Leaf, otherNode)
                    {
                        CheckState = !_hiddenSchemas.Contains(schema),
                    });
                }

                node.Children.Add(otherNode);
            }
        }

        return node;
    }

    private async Task LoadDatabaseSchemasAsync(SchemaNode dbNode)
    {
        dbNode.LazyLoaded = true;
        if (_schemaLoader is null || dbNode.DatabaseName is not { } dbName)
        {
            return;
        }

        IReadOnlyList<string> schemas;
        try
        {
            schemas = await _schemaLoader(dbName);
        }
        catch (Exception)
        {
            return;
        }

        var otherNode = new SchemaNode(
            dbNode.Key + ":other",
            Ui.T("Schemas Other Schemas"),
            SchemaNodeKind.OtherSchemas,
            dbNode)
        {
            IsExpanded = true,
        };
        foreach (var schema in schemas)
        {
            otherNode.Children.Add(new SchemaNode(schema, schema, SchemaNodeKind.Leaf, otherNode)
            {
                CheckState = !_hiddenSchemas.Contains(schema),
            });
        }

        dbNode.Children.Add(otherNode);
        RecomputeSubtree(dbNode);
    }

    // ---------------- 渲染 ----------------

    private void RenderSchemaTree()
    {
        if (_schemaTreeHost is null)
        {
            return;
        }

        _schemaRows.Clear();
        _schemaTreeHost.Children.Clear();
        if (_schemaTreeRoot is null)
        {
            return;
        }

        RenderNode(_schemaTreeRoot, 0);
    }

    private void RenderNode(SchemaNode node, int level)
    {
        if (!MatchesFilter(node))
        {
            return;
        }

        var row = BuildRow(node, level);
        _schemaTreeHost!.Children.Add(row.Row);
        _schemaRows[node.Key] = row;

        if (node.IsExpanded || !string.IsNullOrWhiteSpace(_schemaFilter))
        {
            foreach (var child in node.Children)
            {
                RenderNode(child, level + 1);
            }
        }
    }

    private bool MatchesFilter(SchemaNode node)
    {
        if (string.IsNullOrWhiteSpace(_schemaFilter))
        {
            return true;
        }

        if (node.Label.Contains(_schemaFilter, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return DescendantLeaves(node).Any(leaf =>
            leaf.Label.Contains(_schemaFilter, StringComparison.OrdinalIgnoreCase));
    }

    private SchemaRow BuildRow(SchemaNode node, int level)
    {
        var isActive = ReferenceEquals(node, _schemaActiveNode);
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var arrow = new ToggleButton
        {
            Width = 18,
            Height = 18,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Content = Icons.View(node.IsExpanded ? "chevron-down" : "chevron-right", 14, Palette.Faint),
            IsVisible = node.HasChildren || node.Kind == SchemaNodeKind.Database,
            IsChecked = node.IsExpanded,
        };
        arrow.Click += async (_, _) =>
        {
            node.IsExpanded = !node.IsExpanded;
            if (node.IsExpanded && node.Kind == SchemaNodeKind.Database && !node.LazyLoaded)
            {
                await LoadDatabaseSchemasAsync(node);
            }

            RenderSchemaTree();
        };

        var check = new CheckBox
        {
            IsThreeState = !node.IsLeaf,
            IsChecked = node.CheckState,
            VerticalAlignment = VerticalAlignment.Center,
        };
        check.IsCheckedChanged += (_, _) =>
        {
            if (_suppressSchemaEvents)
            {
                return;
            }

            OnSchemaCheckChanged(node, check.IsChecked);
        };

        var label = new TextBlock
        {
            Text = node.Label,
            FontWeight = node.IsDefaultDatabase ? FontWeight.Bold : FontWeight.Normal,
            Foreground = isActive
                ? new SolidColorBrush(ConnectDialogParity.SelectionText)
                : Palette.Text,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var showAddLink = node.Kind is SchemaNodeKind.AllDatabases or SchemaNodeKind.AllSchemas;
        var addLink = new TextBlock
        {
            Text = Ui.T("Schemas Add Schema"),
            FontSize = 11,
            Foreground = Palette.Faint,
            IsVisible = false,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
        };

        panel.Children.Add(arrow);
        panel.Children.Add(check);
        panel.Children.Add(label);
        if (showAddLink)
        {
            panel.Children.Add(addLink);
        }

        var row = new Border
        {
            Margin = new Thickness(level * 16, 2, 0, 2),
            Background = isActive
                ? new SolidColorBrush(ConnectDialogParity.SelectionBackground)
                : Brushes.Transparent,
            Child = panel,
        };
        if (showAddLink)
        {
            row.PointerEntered += (_, _) => addLink.IsVisible = true;
            row.PointerExited += (_, _) => addLink.IsVisible = false;
        }

        row.PointerPressed += (_, _) =>
        {
            _schemaActiveNode = node;
            RenderSchemaTree();
        };

        return new SchemaRow { Row = row, Arrow = arrow, Check = check, Node = node };
    }

    // ---------------- 勾选联动 ----------------

    private void OnSchemaCheckChanged(SchemaNode node, bool? state)
    {
        if (node.IsLeaf)
        {
            node.CheckState = state == true;
            RecomputeAncestors(node.Parent);
        }
        else
        {
            var value = state == true;
            foreach (var leaf in DescendantLeaves(node))
            {
                leaf.CheckState = value;
            }

            node.CheckState = value;
            RecomputeAncestors(node.Parent);
        }

        SyncRowChecks();
    }

    private void RecomputeAncestors(SchemaNode? node)
    {
        while (node is not null)
        {
            node.CheckState = ComputeState(node);
            node = node.Parent;
        }
    }

    private static void RecomputeSubtree(SchemaNode node)
    {
        foreach (var child in node.Children)
        {
            RecomputeSubtree(child);
        }

        node.CheckState = ComputeState(node);
    }

    private static bool? ComputeState(SchemaNode node)
    {
        var leaves = DescendantLeaves(node).ToList();
        if (leaves.Count == 0)
        {
            return node.CheckState;
        }

        var trueCount = leaves.Count(leaf => leaf.CheckState == true);
        return trueCount == leaves.Count ? true : trueCount == 0 ? false : null;
    }

    private void SyncRowChecks()
    {
        _suppressSchemaEvents = true;
        foreach (var row in _schemaRows.Values)
        {
            row.Check.IsChecked = row.Node.CheckState;
        }

        _suppressSchemaEvents = false;
    }

    private static IEnumerable<SchemaNode> DescendantLeaves(SchemaNode node)
    {
        foreach (var child in node.Children)
        {
            if (child.IsLeaf)
            {
                yield return child;
            }
            else
            {
                foreach (var leaf in DescendantLeaves(child))
                {
                    yield return leaf;
                }
            }
        }
    }

    // ---------------- 工具条动作 ----------------

    private void SetAllExpanded(bool expanded)
    {
        if (_schemaTreeRoot is null)
        {
            return;
        }

        SetAllExpanded(_schemaTreeRoot, expanded);
        RenderSchemaTree();
    }

    private static void SetAllExpanded(SchemaNode node, bool expanded)
    {
        node.IsExpanded = expanded;
        foreach (var child in node.Children)
        {
            SetAllExpanded(child, expanded);
        }
    }

    private async Task RefreshSchemasAsync()
    {
        if (_schemaLoader is null || _currentDatabase is not { } dbName)
        {
            return;
        }

        try
        {
            _initialSchemas = await _schemaLoader(dbName);
        }
        catch (Exception)
        {
            return;
        }

        BuildSchemaTree();
        RenderSchemaTree();
    }

    // ---------------- 底部字段 ----------------

    private Avalonia.Controls.Grid BuildFilterRow(string label, TextBox field)
    {
        var grid = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions(ConnectDialogParity.LabelColumnWidth + ",*,32"),
        };
        var labelBlock = new TextBlock
        {
            Text = label,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 12,
            Foreground = Palette.Muted,
            Margin = new Thickness(0, 0, ConnectDialogParity.LabelRightInset, 0),
        };
        Avalonia.Controls.Grid.SetColumn(labelBlock, 0);

        field.VerticalAlignment = VerticalAlignment.Center;
        Avalonia.Controls.Grid.SetColumn(field, 1);

        var expand = new Button
        {
            Content = Icons.View("expand-all", 14, Palette.Muted),
            Width = 32,
            Height = 32,
            VerticalAlignment = VerticalAlignment.Center,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Foreground = Palette.Muted,
        };
        ToolTip.SetTip(expand, Ui.T("Schemas Expand Editor"));
        expand.Click += (_, _) => OpenMultilineEditor(field, expand);
        Avalonia.Controls.Grid.SetColumn(expand, 2);

        grid.Children.Add(labelBlock);
        grid.Children.Add(field);
        grid.Children.Add(expand);
        return grid;
    }

    private void OpenMultilineEditor(TextBox field, Control anchor)
    {
        var box = new TextBox
        {
            Text = field.Text ?? string.Empty,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 120,
            Width = 320,
        };
        var ok = new Button { Content = Ui.T("OK"), MinWidth = 72, Height = 30 };
        var cancel = new Button { Content = Ui.T("Cancel"), MinWidth = 72, Height = 30 };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { ok, cancel },
        };
        var panel = new StackPanel { Spacing = 8, Width = 320, Children = { box, buttons } };

        Flyout? flyout = null;
        ok.Click += (_, _) =>
        {
            field.Text = box.Text;
            flyout?.Hide();
        };
        cancel.Click += (_, _) => flyout?.Hide();

        flyout = new Flyout { Placement = PlacementMode.BottomEdgeAlignedLeft, Content = panel };
        flyout.ShowAt(anchor);
    }

    // ---------------- 测试连接行 ----------------

    private StackPanel BuildSchemaTestRow()
    {
        var link = new Button
        {
            Content = Ui.T("Test Connection"),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = Palette.Accent,
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        link.Click += async (_, _) => await RunSchemaTestAsync();

        _schemaDriverVersion = new TextBlock
        {
            FontSize = 11,
            Foreground = Palette.Faint,
            VerticalAlignment = VerticalAlignment.Center,
            Text = DriverInfo.Describe(ProviderId),
        };
        _schemaTestResult = new TextBlock { FontSize = 11, Foreground = Palette.Muted, IsVisible = false };

        var line = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { link, _schemaDriverVersion },
        };
        return new StackPanel { Spacing = 4, Children = { line, _schemaTestResult } };
    }

    private async Task RunSchemaTestAsync()
    {
        if (_schemaTestResult is null)
        {
            return;
        }

        _schemaTestResult.IsVisible = true;
        _schemaTestResult.Text = string.Empty;
        var result = await TestConnectionAsync();
        _schemaTestResult.Text = result.Ok
            ? result.Version ?? string.Empty
            : result.Error ?? string.Empty;
        _schemaTestResult.Foreground = result.Ok ? Palette.Success : Palette.Error;
    }

    // ---------------- 隐藏集合 ----------------

    private IReadOnlyList<string>? SelectedHiddenSchemas
    {
        get
        {
            if (!SchemasKnown || _schemaTreeRoot is null)
            {
                return null;
            }

            var leaves = DescendantLeaves(_schemaTreeRoot).ToArray();
            return leaves.Length == 0
                ? null
                : leaves.Where(leaf => leaf.CheckState != true).Select(leaf => leaf.Key).ToArray();
        }
    }
}
