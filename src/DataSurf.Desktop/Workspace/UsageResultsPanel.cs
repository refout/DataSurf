using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Schema;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Workspace;

/// <summary>结果树展开后的一行：节点与缩进层级。</summary>
internal sealed record UsageRow(UsageTreeNode Node, int Depth);

/// <summary>
/// 查找用法结果面板：五条过滤、九种分组口径、排除 / 包含 / 移除、最近查找。
/// 查询逻辑在 Core 层 <see cref="UsageSearch"/>，本类只做装配与交互；
/// 过滤与分组选择持久化到 <see cref="UiSettings"/>，跨重启保留。
/// </summary>
internal sealed class UsageResultsPanel : Window
{
    private readonly IDbSession _session;
    private readonly UiSettings _settings;
    private string _targetContainer;
    private string _targetName;
    private readonly Action<UsageHit> _onJump;
    private readonly ListBox _list = new();
    private readonly TextBlock _status = new();
    private readonly TextBlock _preview = new();
    private readonly Button _sortButton = new();
    private readonly List<UsageRow> _rows = new();
    private readonly HashSet<string> _collapsed = new(StringComparer.Ordinal);
    private UsageTreeNode? _operatedNode;
    private UsageResultModel _model = new(Array.Empty<UsageHit>());
    private string? _previewText;
    private bool _loaded;

    private static readonly GroupingOption[] GroupingOptions =
    {
        new(UsageGroupingMode.Object, "Group by Object"),
        new(UsageGroupingMode.Directory, "Group by Directory"),
        new(UsageGroupingMode.DirectoryStructure, "Group by Directory Structure"),
        new(UsageGroupingMode.FileStructure, "Group by File Structure"),
        new(UsageGroupingMode.FlattenModules, "Flatten Modules"),
        new(UsageGroupingMode.Module, "Group by Module"),
        new(UsageGroupingMode.Scope, "Group by Scope"),
        new(UsageGroupingMode.UsageType, "Group by Usage Type"),
        new(UsageGroupingMode.ShortFilePath, "Short File Path"),
    };

    internal sealed record GroupingOption(UsageGroupingMode Mode, string Label)
    {
        public override string ToString() => Ui.T(Label);
    }

    private UsageResultsPanel(
        IDbSession session,
        string targetContainer,
        string targetName,
        Action<UsageHit> onJump,
        UiSettings? settings)
    {
        _session = session;
        _targetContainer = targetContainer;
        _targetName = targetName;
        _onJump = onJump;
        _settings = settings ?? UiSettings.CreateDefault();

        Title = Ui.T("Find Usages Title", targetName);
        Width = 1000;
        Height = 640;
        MinWidth = 640;
        MinHeight = 420;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        BuildLayout();
        _model.ApplySettings(_settings);
        Opened += async (_, _) => await LoadAsync();
    }

    /// <summary>打开结果面板；会话为空时不建空窗，由调用方提示。</summary>
    public static UsageResultsPanel Show(
        Window? owner,
        IDbSession session,
        string container,
        string name,
        Action<UsageHit> onJump,
        UiSettings? settings = null)
    {
        var panel = new UsageResultsPanel(session, container, name, onJump, settings);
        if (owner is null)
        {
            panel.Show();
        }
        else
        {
            panel.Show(owner);
        }

        return panel;
    }

    internal int ResultsCountForTest => _model.TotalCount;

    internal int GroupCountForTest => _model.GroupCount;

    internal int VisibleCountForTest => _model.VisibleCount;

    internal int FilteredCountForTest => _model.FilteredCount;

    internal int TreeDepthForTest => UsageTreeBuilder.Depth(_model.Tree);

    internal int RecentCountForTest => _model.Recent.Count;

    internal UsageGroupingMode CurrentGroupingForTest => _model.Grouping;

    internal UiSettings SettingsForTest => _settings;

    internal string? PreviewForTest => string.IsNullOrWhiteSpace(_previewText) ? null : _previewText;

    internal UsageHit? SelectedHitForTest { get; private set; }

    internal bool IsLoadedForTest => _loaded;

    internal Task RerunForTestAsync() => LoadAsync();

    internal void ToggleSortForTest()
    {
        _model.CycleSortMode();
        RefreshList();
    }

    internal void SetFilterForTest(UsageFilterKind kind, bool value)
    {
        _model.SetFilter(kind, value);
        Persist();
        RefreshList();
    }

    internal void SetGroupingForTest(UsageGroupingMode mode)
    {
        _model.SetGrouping(mode);
        Persist();
        RefreshList();
    }

    internal void ExcludeSelectedForTest()
    {
        _operatedNode = SelectedNode();
        _model.ExcludeNode(_operatedNode);
        RefreshList();
    }

    internal void IncludeSelectedForTest()
    {
        _model.IncludeNode(_operatedNode);
        RefreshList();
    }

    internal void RemoveSelectedForTest()
    {
        _operatedNode = SelectedNode();
        _model.RemoveNode(_operatedNode);
        RefreshList();
    }

    internal void PersistSettingsForTest()
    {
        _model.WriteSettings(_settings);
        _settings.Save();
    }

    internal void SelectFirstForTest()
    {
        var hitIndex = _rows.FindIndex(static row => row.Node.IsLeaf);
        if (hitIndex >= 0)
        {
            _list.SelectedIndex = hitIndex;
        }
    }

    internal UsageHit? ActivateFirstForTest()
    {
        var row = _rows.FirstOrDefault(static item => item.Node.IsLeaf);
        if (row is null)
        {
            return null;
        }

        _list.SelectedIndex = _rows.IndexOf(row);
        _onJump(row.Node.Hit!);
        return row.Node.Hit;
    }

    private void BuildLayout()
    {
        var rerun = new Button { Content = Ui.T("Re-Search"), MinWidth = 88 };
        rerun.Click += async (_, _) => await LoadAsync();

        var groupingBox = new ComboBox
        {
            MinWidth = 150,
            ItemsSource = GroupingOptions,
        };
        groupingBox.SelectionChanged += (_, _) =>
        {
            if (groupingBox.SelectedItem is GroupingOption option)
            {
                _model.SetGrouping(option.Mode);
                Persist();
                RefreshList();
            }
        };

        var filters = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                MakeFilter(UsageFilterKind.Comments, "Filter Comments", _settings.UsageFilterComments),
                MakeFilter(UsageFilterKind.GeneratedCode, "Filter Generated Code", _settings.UsageFilterGeneratedCode),
                MakeFilter(UsageFilterKind.Imports, "Filter Imports", _settings.UsageFilterImports),
                MakeFilter(UsageFilterKind.ReadAccess, "Read Access", _settings.UsageFilterReadAccess),
                MakeFilter(UsageFilterKind.WriteAccess, "Write Access", _settings.UsageFilterWriteAccess),
            },
        };

        var recentButton = new Button { Content = Ui.T("Recent Searches"), MinWidth = 88 };
        recentButton.Click += (_, _) => ShowRecent();

        _sortButton.MinWidth = 110;
        _sortButton.Click += (_, _) =>
        {
            _model.CycleSortMode();
            RefreshList();
        };

        _status.Foreground = Palette.Muted;
        _status.FontSize = 11;
        _status.VerticalAlignment = VerticalAlignment.Center;

        var toolbar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Margin = new Thickness(12, 10, 12, 8),
            Children =
            {
                rerun,
                groupingBox,
                filters,
                new Panel { HorizontalAlignment = HorizontalAlignment.Stretch },
                recentButton,
                _sortButton,
                _status,
            },
        };

        _list.Background = Brushes.Transparent;
        _list.SelectionMode = SelectionMode.Single;
        _list.SelectionChanged += OnSelectionChanged;
        _list.DoubleTapped += (_, _) => ActivateSelected();
        _list.KeyDown += OnListKeyDown;
        _list.PointerReleased += OnListPointerReleased;

        var previewBorder = new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.BorderSoft,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(12, 8, 12, 10),
            Child = _preview,
        };
        _preview.FontFamily = Palette.MonoFont;
        _preview.FontSize = 12;
        _preview.TextWrapping = TextWrapping.Wrap;
        _preview.LineHeight = 18;

        var root = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(toolbar, Dock.Top);
        DockPanel.SetDock(previewBorder, Dock.Bottom);
        root.Children.Add(toolbar);
        root.Children.Add(previewBorder);
        root.Children.Add(_list);
        Content = root;

        RefreshSortLabel();
    }

    private CheckBox MakeFilter(UsageFilterKind kind, string label, bool isChecked)
    {
        var box = new CheckBox
        {
            Content = Ui.T(label),
            IsChecked = isChecked,
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        box.IsCheckedChanged += (_, _) =>
        {
            _model.SetFilter(kind, box.IsChecked == true);
            Persist();
            RefreshList();
        };
        return box;
    }

    private async Task LoadAsync(string? container = null, string? name = null)
    {
        if (container is not null && name is not null)
        {
            _targetContainer = container;
            _targetName = name;
        }

        _status.Text = Ui.T("Searching Usages…");
        IReadOnlyList<UsageHit> hits;
        try
        {
            hits = await UsageSearch.LoadAsync(_session, _targetContainer, _targetName, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            _status.Text = Ui.T("Find Usages Failed", ex.Message);
            return;
        }

        _model = new UsageResultModel(hits);
        _model.ApplySettings(_settings);
        _model.RecordRecent(_targetContainer, _targetName);
        _loaded = true;
        RefreshList();
        _status.Text = Ui.T("Usage Summary", _model.TotalCount, _model.GroupCount, TreeDepthForTest);
    }

    private void RefreshList()
    {
        _rows.Clear();
        BuildRows(_model.Tree, 0, _rows);
        _list.ItemsSource = _rows.Select(BuildRow).ToArray();
        _list.SelectedIndex = _rows.Count > 0 ? 0 : -1;
        RefreshSortLabel();
    }

    private void BuildRows(IReadOnlyList<UsageTreeNode> nodes, int depth, List<UsageRow> rows)
    {
        foreach (var node in nodes)
        {
            rows.Add(new UsageRow(node, depth));
            if (!node.IsLeaf && !_collapsed.Contains(node.Key))
            {
                BuildRows(node.Children, depth + 1, rows);
            }
        }
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        var node = SelectedNode();
        SelectedHitForTest = node?.Hit;
        if (SelectedHitForTest is null)
        {
            _preview.Inlines?.Clear();
            _previewText = null;
            return;
        }

        ShowPreview(SelectedHitForTest);
    }

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            ActivateSelected();
        }
    }

    private void OnListPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.GetCurrentPoint(_list).Properties.IsRightButtonPressed)
        {
            ShowResultMenu();
        }
    }

    private void ActivateSelected()
    {
        var node = SelectedNode();
        if (node?.Hit is { } hit)
        {
            _onJump(hit);
        }
    }

    private UsageTreeNode? SelectedNode() =>
        _list.SelectedIndex >= 0 && _list.SelectedIndex < _rows.Count
            ? _rows[_list.SelectedIndex].Node
            : null;

    private void ShowResultMenu()
    {
        var flyout = new MenuFlyout();
        var include = new MenuItem { Header = Ui.T("Include (Restore Excluded)") };
        include.Click += (_, _) => IncludeSelectedForTest();
        var exclude = new MenuItem { Header = Ui.T("Exclude") };
        exclude.Click += (_, _) => ExcludeSelectedForTest();
        var remove = new MenuItem { Header = Ui.T("Remove") };
        remove.Click += (_, _) => RemoveSelectedForTest();
        flyout.Items.Add(include);
        flyout.Items.Add(exclude);
        flyout.Items.Add(remove);
        flyout.ShowAt(_list);
    }

    private void ShowRecent()
    {
        var recent = _model.Recent;
        var box = new ListBox
        {
            Background = Brushes.Transparent,
            ItemsSource = recent.Select(FormatRecent).ToArray(),
            Margin = new Thickness(8),
        };
        var window = new Window
        {
            Width = 460,
            Height = 380,
            Title = Ui.T("Recent Find Usages"),
            Background = Palette.Surface,
            Content = box,
        };
        box.DoubleTapped += (_, _) =>
        {
            if (box.SelectedIndex >= 0 && box.SelectedIndex < recent.Count)
            {
                var entry = recent[box.SelectedIndex];
                window.Close();
                _ = LoadAsync(entry.Container, entry.Name);
            }
        };
        window.Show();
    }

    private static string FormatRecent(UsageRecentEntry entry) =>
        entry.Container + "." + entry.Name + " · " + Ui.T("Hit Count", entry.HitCount, entry.At.ToString("HH:mm:ss"));

    private Control BuildRow(UsageRow row)
    {
        var indent = new Thickness(row.Depth * 18 + 8, 2, 8, 2);
        if (row.Node.IsLeaf)
        {
            return BuildHitRow(row.Node, indent);
        }

        var chevron = new TextBlock
        {
            Text = _collapsed.Contains(row.Node.Key) ? "▶" : "▼",
            FontSize = 10,
            Foreground = Palette.Muted,
            Width = 16,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var branch = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = indent,
            Children = { chevron, BuildBranchContent(row.Node) },
        };
        chevron.PointerPressed += (_, _) =>
        {
            if (!_collapsed.Remove(row.Node.Key))
            {
                _collapsed.Add(row.Node.Key);
            }

            RefreshList();
        };
        return branch;
    }

    private static Control BuildBranchContent(UsageTreeNode node)
    {
        var kind = new TextBlock
        {
            Text = node.KindLabel,
            FontSize = 11,
            Foreground = Palette.Faint,
            Width = 56,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var name = new TextBlock
        {
            Text = node.Label,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var count = new TextBlock
        {
            Text = "(" + node.HitCount + ")",
            FontSize = 11,
            Foreground = Palette.Muted,
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { kind, name, count },
        };
    }

    private Control BuildHitRow(UsageTreeNode node, Thickness margin)
    {
        var hit = node.Hit!;
        var line = new TextBlock
        {
            Text = hit.Line > 0 ? hit.Line.ToString() : "·",
            FontSize = 11,
            Foreground = Palette.RowNumber,
            Width = 56,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Right,
        };

        var text = new TextBlock
        {
            FontSize = 12,
            Foreground = Palette.Text,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (text.Inlines is not null)
        {
            AppendHighlighted(text.Inlines, hit.LineText, hit.Highlights, Palette.Text);
        }

        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = margin,
            Children = { line, text },
        };
    }

    private void ShowPreview(UsageHit hit)
    {
        var inlines = _preview.Inlines;
        if (inlines is null)
        {
            return;
        }

        inlines.Clear();
        _previewText = string.Empty;
        if (!string.IsNullOrEmpty(hit.ContextBefore))
        {
            inlines.Add(new Run(hit.ContextBefore) { Foreground = Palette.Comment });
            inlines.Add(new Run("\n"));
            _previewText += hit.ContextBefore + "\n";
        }

        AppendHighlighted(inlines, hit.LineText, hit.Highlights, Palette.TextStrong);
        _previewText += hit.LineText;
        if (!string.IsNullOrEmpty(hit.ContextAfter))
        {
            inlines.Add(new Run("\n"));
            inlines.Add(new Run(hit.ContextAfter) { Foreground = Palette.Comment });
            _previewText += "\n" + hit.ContextAfter;
        }
    }

    private static void AppendHighlighted(InlineCollection inlines, string line, IReadOnlyList<UsageTextSpan> spans, IBrush defaultBrush)
    {
        if (spans.Count == 0)
        {
            inlines.Add(new Run(line) { Foreground = defaultBrush });
            return;
        }

        var cursor = 0;
        foreach (var span in spans)
        {
            var spanStart = Math.Min(span.Start, line.Length);
            var spanLength = Math.Min(span.Length, line.Length - spanStart);
            if (spanStart > cursor)
            {
                inlines.Add(new Run(line[cursor..spanStart]) { Foreground = defaultBrush });
            }

            inlines.Add(new Run(line.Substring(spanStart, spanLength))
            {
                Foreground = Palette.Accent,
                FontWeight = FontWeight.SemiBold,
            });
            cursor = spanStart + spanLength;
        }

        if (cursor < line.Length)
        {
            inlines.Add(new Run(line[cursor..]) { Foreground = defaultBrush });
        }
    }

    private void Persist()
    {
        _model.WriteSettings(_settings);
        _settings.Save();
    }

    private void RefreshSortLabel() =>
        _sortButton.Content = _model.SortMode == UsageSortMode.ByObject ? Ui.T("Sort by Object") : Ui.T("Sort by File");
}
