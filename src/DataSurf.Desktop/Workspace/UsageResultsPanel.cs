using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Workspace;

/// <summary>结果列表节点：分组头或单条命中。</summary>
internal abstract record UsageNode;

internal sealed record GroupNode(UsageGroupView Group) : UsageNode;

internal sealed record HitNode(UsageGroupView Group, UsageHit Hit) : UsageNode;

/// <summary>
/// 查找用法结果面板：按被引用对象分组展示命中，支持折叠、排序、仅看当前组、
/// 上下文预览，双击 / 回车经既有文档 / 网格打开路径跳转。查询逻辑在 Core 层
/// <see cref="UsageSearch"/>，本类只做装配与交互。
/// </summary>
internal sealed class UsageResultsPanel : Window
{
    private readonly IDbSession _session;
    private readonly string _targetContainer;
    private readonly string _targetName;
    private readonly Action<UsageHit> _onJump;
    private readonly ListBox _list = new();
    private readonly TextBlock _status = new();
    private readonly TextBlock _preview = new();
    private readonly CheckBox _onlyActiveGroup = new();
    private readonly Button _sortButton = new();
    private readonly List<UsageNode> _nodes = new();
    private UsageResultModel _model = new(Array.Empty<UsageHit>());
    private string? _previewText;
    private bool _loaded;

    private UsageResultsPanel(
        IDbSession session,
        string targetContainer,
        string targetName,
        Action<UsageHit> onJump)
    {
        _session = session;
        _targetContainer = targetContainer;
        _targetName = targetName;
        _onJump = onJump;

        Title = "查找用法 · " + targetName;
        Width = 1000;
        Height = 640;
        MinWidth = 640;
        MinHeight = 420;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        BuildLayout();
        Opened += async (_, _) => await LoadAsync();
    }

    /// <summary>打开结果面板；会话为空时不建空窗，由调用方提示。</summary>
    public static UsageResultsPanel Show(
        Window? owner,
        IDbSession session,
        string container,
        string name,
        Action<UsageHit> onJump)
    {
        var panel = new UsageResultsPanel(session, container, name, onJump);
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

    internal string? PreviewForTest => string.IsNullOrWhiteSpace(_previewText) ? null : _previewText;

    internal UsageHit? SelectedHitForTest { get; private set; }

    internal UsageGroupView? FirstGroupForTest => _model.Groups.FirstOrDefault();

    internal bool OnlyActiveGroupForTest => _model.ShowOnlyActiveGroup;

    internal async Task RerunForTestAsync() => await LoadAsync();

    internal void ToggleSortForTest() => _model.CycleSortMode();

    internal void ToggleActiveGroupFilterForTest() =>
        _model.SetShowOnlyActiveGroup(!_model.ShowOnlyActiveGroup);

    internal void SelectFirstForTest()
    {
        var hitIndex = _nodes.FindIndex(static node => node is HitNode);
        if (hitIndex >= 0)
        {
            _list.SelectedIndex = hitIndex;
        }
    }

    internal UsageHit? ActivateFirstForTest()
    {
        var node = _nodes.FirstOrDefault(static item => item is HitNode);
        if (node is not HitNode hitNode)
        {
            return null;
        }

        _list.SelectedIndex = _nodes.IndexOf(hitNode);
        _onJump(hitNode.Hit);
        return hitNode.Hit;
    }

    private void BuildLayout()
    {
        var rerun = new Button { Content = "重新搜索", MinWidth = 88 };
        rerun.Click += async (_, _) => await LoadAsync();

        _onlyActiveGroup.Content = "仅当前组";
        _onlyActiveGroup.IsCheckedChanged += (_, _) =>
            _model.SetShowOnlyActiveGroup(_onlyActiveGroup.IsChecked == true);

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
            Children = { rerun, _onlyActiveGroup, _sortButton, new Panel { HorizontalAlignment = HorizontalAlignment.Stretch }, _status },
        };

        _list.Background = Brushes.Transparent;
        _list.SelectionMode = SelectionMode.Single;
        _list.SelectionChanged += OnSelectionChanged;
        _list.DoubleTapped += (_, _) => ActivateSelected();
        _list.KeyDown += OnListKeyDown;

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

    private async Task LoadAsync()
    {
        _status.Text = "正在查找用法…";
        IReadOnlyList<UsageHit> hits;
        try
        {
            hits = await UsageSearch.LoadAsync(_session, _targetContainer, _targetName, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            _status.Text = "查找失败：" + ex.Message;
            return;
        }

        _model = new UsageResultModel(hits);
        _loaded = true;
        RefreshList();
        _status.Text = _model.TotalCount + " 处命中 · " + _model.GroupCount + " 个分组";
    }

    private void RefreshList()
    {
        _nodes.Clear();
        foreach (var group in _model.Groups)
        {
            _nodes.Add(new GroupNode(group));
            foreach (var hit in group.Hits)
            {
                _nodes.Add(new HitNode(group, hit));
            }
        }

        _list.ItemsSource = _nodes.Select(BuildNodeRow).ToArray();
        _list.SelectedIndex = _nodes.Count > 0 ? 0 : -1;
        RefreshSortLabel();
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        var node = SelectedNode();
        SelectedHitForTest = (node as HitNode)?.Hit;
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

    private void ActivateSelected()
    {
        if (SelectedNode() is HitNode hitNode)
        {
            _onJump(hitNode.Hit);
        }
    }

    private UsageNode? SelectedNode() =>
        _list.SelectedIndex >= 0 && _list.SelectedIndex < _nodes.Count
            ? _nodes[_list.SelectedIndex]
            : null;

    private Control BuildNodeRow(UsageNode node) => node switch
    {
        GroupNode groupNode => BuildGroupRow(groupNode.Group),
        HitNode hitNode => BuildHitRow(hitNode.Group, hitNode.Hit),
        _ => new TextBlock(),
    };

    private Control BuildGroupRow(UsageGroupView group)
    {
        var chevron = new TextBlock
        {
            Text = group.Expanded ? "▼" : "▶",
            FontSize = 10,
            Foreground = Palette.Muted,
            Width = 16,
            VerticalAlignment = VerticalAlignment.Center,
        };
        chevron.PointerPressed += (_, _) => _model.ToggleExpanded(group.QualifiedName);

        var kind = new TextBlock
        {
            Text = group.KindLabel,
            FontSize = 11,
            Foreground = Palette.Faint,
            Width = 56,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var name = new TextBlock
        {
            Text = group.Name,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var schema = new TextBlock
        {
            Text = group.Schema,
            FontSize = 11,
            Foreground = Palette.Muted,
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var count = new TextBlock
        {
            Text = "(" + group.Hits.Count + ")",
            FontSize = 11,
            Foreground = Palette.Muted,
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };

        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(8, 4, 8, 4),
            Children = { chevron, kind, name, schema, count },
        };
    }

    private Control BuildHitRow(UsageGroupView group, UsageHit hit)
    {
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
            Margin = new Thickness(28, 2, 8, 2),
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

    private void RefreshSortLabel() =>
        _sortButton.Content = _model.SortMode == UsageSortMode.ByObject ? "排序：按对象" : "排序：按文件";

    /// <summary>自检加载完成标记，供等待首轮查询结束。</summary>
    internal bool IsLoadedForTest => _loaded;
}
