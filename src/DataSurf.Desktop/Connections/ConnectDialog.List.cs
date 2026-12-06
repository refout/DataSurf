using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Connections;

/// <summary>
/// 左侧数据源列表：草稿项按数据库类型分组，按钮完成新增、复制、删除与上下移动；
/// 列表只维护对话框内的草稿，落盘由外壳层接结果快照处理。
/// </summary>
internal sealed partial class ConnectDialog : Window
{
    private readonly StackPanel _draftListHost = new() { Spacing = 2 };
    private readonly Panel _emptyState = new();
    private Button? _addDraftButton;
    private Button? _duplicateDraftButton;
    private Button? _deleteDraftButton;
    private Button? _moveUpButton;
    private Button? _moveDownButton;

    private Control BuildDataSourceList()
    {
        var add = new Button { Content = "新增", Height = 26, MinHeight = 26, Padding = new Thickness(10, 0), FontSize = 12 };
        add.Click += (_, _) => AddDraft();
        _addDraftButton = add;

        var duplicate = new Button { Content = "复制", Height = 26, MinHeight = 26, Padding = new Thickness(10, 0), FontSize = 12 };
        duplicate.Click += (_, _) => DuplicateDraft();
        _duplicateDraftButton = duplicate;

        var delete = new Button { Content = "删除", Height = 26, MinHeight = 26, Padding = new Thickness(10, 0), FontSize = 12 };
        delete.Click += (_, _) => DeleteDraft();
        _deleteDraftButton = delete;

        var up = new Button { Content = "上移", Height = 26, MinHeight = 26, Padding = new Thickness(10, 0), FontSize = 12 };
        up.Click += (_, _) => MoveDraft(-1);
        _moveUpButton = up;

        var down = new Button { Content = "下移", Height = 26, MinHeight = 26, Padding = new Thickness(10, 0), FontSize = 12 };
        down.Click += (_, _) => MoveDraft(1);
        _moveDownButton = down;

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(10, 8, 10, 8),
            Children = { add, duplicate, delete, up, down },
        };

        var emptyHint = new TextBlock
        {
            Text = "还没有数据源。新建一个连接，或从团队配置包导入。",
            FontSize = 12,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(10, 18, 10, 10),
        };
        var emptyAdd = new Button { Content = "新建连接", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(10, 0, 10, 0) };
        emptyAdd.Click += (_, _) => AddDraft();
        _emptyState.Children.Add(emptyHint);
        _emptyState.Children.Add(emptyAdd);

        var scroll = new ScrollViewer { Content = _draftListHost, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };

        var panel = new DockPanel();
        DockPanel.SetDock(actions, Dock.Top);
        panel.Children.Add(actions);
        panel.Children.Add(scroll);
        panel.Children.Add(_emptyState);
        return panel;
    }

    private void RenderDraftList()
    {
        _draftListHost.Children.Clear();
        _emptyState.IsVisible = _drafts.Count == 0;

        foreach (var group in DataSourceGrouping.Group(_drafts))
        {
            _draftListHost.Children.Add(GroupHeader(group.Key));
            foreach (var draft in group)
            {
                _draftListHost.Children.Add(BuildDraftRow(draft));
            }
        }

        if (_duplicateDraftButton is { } duplicate)
        {
            duplicate.IsEnabled = _selectedDraft is not null;
        }

        if (_deleteDraftButton is { } delete)
        {
            delete.IsEnabled = _selectedDraft is not null;
        }

        var canMoveUp = _selectedDraft is not null && _drafts.IndexOf(_selectedDraft) > 0;
        var canMoveDown = _selectedDraft is not null && _drafts.IndexOf(_selectedDraft) < _drafts.Count - 1;
        if (_moveUpButton is { } up)
        {
            up.IsEnabled = canMoveUp;
        }

        if (_moveDownButton is { } down)
        {
            down.IsEnabled = canMoveDown;
        }
    }

    private static Control GroupHeader(string title) => new TextBlock
    {
        Text = title,
        FontSize = 11,
        FontWeight = FontWeight.SemiBold,
        Foreground = Palette.Faint,
        Margin = new Thickness(10, 8, 10, 4),
    };

    private Control BuildDraftRow(DataSourceDraft draft)
    {
        var name = new TextBlock
        {
            Text = draft.Profile.Name,
            FontSize = 12,
            Foreground = Palette.Text,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var providerLabel = new TextBlock
        {
            Text = ProviderLabel(draft.Profile.ProviderId),
            FontSize = 10,
            Foreground = Palette.Faint,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var badges = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { },
        };
        if (draft.Profile.ReadOnly)
        {
            badges.Children.Add(Badge("只读", Palette.Muted));
        }

        if (DataSourceBadges.IsProduction(draft.Profile))
        {
            badges.Children.Add(Badge("生产", Palette.Accent));
        }

        var icon = ProviderBrand.View(draft.Profile.ProviderId, 14);
        var line = new DockPanel
        {
            Margin = new Thickness(10, 4, 10, 4),
            Children =
            {
                badges,
                new StackPanel
                {
                    Spacing = 1,
                    Children = { name, providerLabel },
                },
                icon,
            },
        };
        DockPanel.SetDock(badges, Dock.Right);
        DockPanel.SetDock(icon, Dock.Left);

        var selected = ReferenceEquals(draft, _selectedDraft);
        var border = new Border
        {
            CornerRadius = new CornerRadius(4),
            Background = selected ? Palette.SurfaceAlt : Brushes.Transparent,
            Child = line,
            Tag = draft,
        };
        border.PointerPressed += (_, _) => SelectDraft(draft);
        return border;
    }

    private static Control Badge(string text, IBrush brush) => new Border
    {
        Padding = new Thickness(5, 1),
        CornerRadius = new CornerRadius(3),
        Child = new TextBlock { Text = text, FontSize = 10, Foreground = brush },
    };

    private void SelectDraft(DataSourceDraft draft)
    {
        if (ReferenceEquals(draft, _selectedDraft))
        {
            return;
        }

        CaptureCurrent();
        _selectedDraft = draft;
        Prefill(draft.Profile);
        SyncColorTag();
        RenderDraftList();
    }

    private void AddDraft()
    {
        CaptureCurrent();
        var draft = BlankDraft();
        _drafts.Add(draft);
        _selectedDraft = draft;
        Prefill(draft.Profile);
        SyncColorTag();
        RenderDraftList();
    }

    private void DuplicateDraft()
    {
        if (_selectedDraft is null)
        {
            return;
        }

        CaptureCurrent();
        var copy = new DataSourceDraft
        {
            Id = NewDraftId(),
            Profile = _selectedDraft.Profile with { Name = _selectedDraft.Profile.Name + " 副本" },
            ColorTag = _selectedDraft.ColorTag,
            IsNew = true,
        };
        var index = _drafts.IndexOf(_selectedDraft);
        _drafts.Insert(index + 1, copy);
        _selectedDraft = copy;
        Prefill(copy.Profile);
        SyncColorTag();
        RenderDraftList();
    }

    private void DeleteDraft()
    {
        if (_selectedDraft is null)
        {
            return;
        }

        if (_selectedDraft.Profile.Name.Length > 0)
        {
            _deletedNames.Add(_selectedDraft.Profile.Name);
        }

        _drafts.Remove(_selectedDraft);
        _selectedDraft = _drafts.Count > 0 ? _drafts[0] : null;
        if (_selectedDraft is not null)
        {
            Prefill(_selectedDraft.Profile);
        }

        RenderDraftList();
    }

    private void MoveDraft(int direction)
    {
        if (_selectedDraft is null)
        {
            return;
        }

        var index = _drafts.IndexOf(_selectedDraft);
        var target = index + direction;
        if (target < 0 || target >= _drafts.Count)
        {
            return;
        }

        (_drafts[index], _drafts[target]) = (_drafts[target], _drafts[index]);
        RenderDraftList();
    }

    private static string ProviderLabel(string providerId) => providerId.ToLowerInvariant() switch
    {
        "postgres" or "postgresql" => "PostgreSQL",
        "sqlite" => "SQLite",
        "mysql" => "MySQL",
        "sqlserver" or "mssql" => "SQL Server",
        "redis" => "Redis",
        _ => providerId,
    };

    private static DataSourceDraft BlankDraft() => new()
    {
        Id = NewDraftId(),
        Profile = new ConnectionProfile("postgres", string.Empty, string.Empty),
        IsNew = true,
    };

    private static string NewDraftId() => "draft-" + Guid.NewGuid().ToString("N")[..8];
}

/// <summary>对话框内的一条数据源草稿；落盘结构由外壳层转成 <see cref="SavedConnection"/>。</summary>
internal sealed class DataSourceDraft
{
    public required string Id { get; init; }

    public required ConnectionProfile Profile { get; set; }

    public string? ColorTag { get; set; }

    public bool IsNew { get; set; }
}

/// <summary>草稿分组：按数据库类型归组，组序按首次出现顺序。</summary>
internal static class DataSourceGrouping
{
    public static IReadOnlyList<IGrouping<string, DataSourceDraft>> Group(IReadOnlyList<DataSourceDraft> drafts) =>
        drafts
            .GroupBy(draft => ProviderLabel(draft.Profile.ProviderId), StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private static string ProviderLabel(string providerId) => providerId.ToLowerInvariant() switch
    {
        "postgres" or "postgresql" => "PostgreSQL",
        "sqlite" => "SQLite",
        "mysql" => "MySQL",
        "sqlserver" or "mssql" => "SQL Server",
        "redis" => "Redis",
        _ => providerId,
    };
}

/// <summary>列表徽标派生：只读与会话环境标记。</summary>
internal static class DataSourceBadges
{
    public static bool IsReadOnly(ConnectionProfile profile) => profile.ReadOnly;

    public static bool IsProduction(ConnectionProfile profile) =>
        profile.Environment?.Trim().Equals("生产", StringComparison.OrdinalIgnoreCase) == true;
}
