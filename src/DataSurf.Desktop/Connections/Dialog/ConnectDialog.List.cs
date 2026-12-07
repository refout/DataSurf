using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>
/// 左侧数据源列表：草稿按数据库类型分组（可折叠），行内带颜色点与徽标；
/// 拖拽调整顺序，新增/复制/删除按钮作用于当前选中草稿。
/// </summary>
internal sealed partial class ConnectDialog : Window
{
    private readonly StackPanel _draftListHost = new() { Spacing = 4 };
    private readonly Panel _emptyState = new();
    private Button? _addDraftButton;
    private Button? _duplicateDraftButton;
    private Button? _deleteDraftButton;
    private readonly HashSet<string> _collapsedGroups = new(StringComparer.OrdinalIgnoreCase);

    private Control BuildDataSourceList()
    {
        var add = new Button { Content = "新增", Height = 32, MinHeight = 32, Padding = new Thickness(12, 0), FontSize = 12 };
        add.Click += (_, _) => AddDraft();
        _addDraftButton = add;

        var duplicate = new Button { Content = "复制", Height = 32, MinHeight = 32, Padding = new Thickness(12, 0), FontSize = 12 };
        duplicate.Click += (_, _) => DuplicateDraft();
        _duplicateDraftButton = duplicate;

        var delete = new Button { Content = "删除", Height = 32, MinHeight = 32, Padding = new Thickness(12, 0), FontSize = 12 };
        delete.Click += (_, _) => DeleteDraft();
        _deleteDraftButton = delete;

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(12, 8, 12, 8),
            Children = { add, duplicate, delete },
        };

        var emptyHint = new TextBlock
        {
            Text = "还没有数据源。新建一个连接，或从团队配置包导入。",
            FontSize = 12,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(12, 16, 12, 8),
        };
        var emptyAdd = new Button { Content = "新建连接", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(12, 0, 12, 0) };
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
            var collapsed = _collapsedGroups.Contains(group.Key);
            var header = BuildGroupHeader(group.Key, group.Count(), collapsed);
            _draftListHost.Children.Add(header);
            if (collapsed)
            {
                continue;
            }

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
    }

    private Control BuildGroupHeader(string title, int count, bool collapsed)
    {
        var chevron = new TextBlock
        {
            Text = collapsed ? "▸" : "▾",
            FontSize = 11,
            Foreground = Palette.Faint,
            Width = 16,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var label = new TextBlock
        {
            Text = title,
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.Faint,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var badge = new TextBlock
        {
            Text = count.ToString(),
            FontSize = 10,
            Foreground = Palette.Faint,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };

        var header = new Border
        {
            Padding = new Thickness(12, 8, 12, 4),
            Child = new DockPanel
            {
                Children = { badge, chevron, label },
            },
            Tag = title,
        };
        DockPanel.SetDock(badge, Dock.Right);
        header.PointerPressed += (_, _) =>
        {
            if (!_collapsedGroups.Remove(title))
            {
                _collapsedGroups.Add(title);
            }

            RenderDraftList();
        };
        return header;
    }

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
            Spacing = 8,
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

        var dot = ColorDot(draft.ColorTag);
        var icon = ProviderBrand.View(draft.Profile.ProviderId, 16);
        var line = new DockPanel
        {
            Margin = new Thickness(12, 4, 12, 4),
            Children =
            {
                badges,
                new StackPanel
                {
                    Spacing = 4,
                    Children = { name, providerLabel },
                },
                icon,
            },
        };
        if (dot is not null)
        {
            line.Children.Add(dot);
        }

        DockPanel.SetDock(badges, Dock.Right);
        DockPanel.SetDock(icon, Dock.Left);
        if (dot is not null)
        {
            DockPanel.SetDock(dot, Dock.Left);
        }

        var selected = ReferenceEquals(draft, _selectedDraft);
        var border = new Border
        {
            CornerRadius = new CornerRadius(4),
            Background = selected ? Palette.SurfaceAlt : Brushes.Transparent,
            Child = line,
            Tag = draft,
        };
        border.PointerPressed += (_, _) => SelectDraft(draft);
        AttachDragDrop(border, draft);
        return border;
    }

    private static Control? ColorDot(string? tag)
    {
        var brush = tag switch
        {
            "蓝" => Palette.Accent,
            "绿" => Palette.Edit,
            "黄" => Palette.Warning,
            "红" => Palette.Error,
            "紫" => Palette.Identifier,
            _ => null,
        };
        if (brush is null)
        {
            return null;
        }

        return new Border
        {
            Width = 10,
            Height = 10,
            CornerRadius = new CornerRadius(5),
            Background = brush,
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    private void AttachDragDrop(Border row, DataSourceDraft draft)
    {
        DragDrop.SetAllowDrop(row, true);
        row.PointerPressed += async (_, e) =>
        {
            var data = new DataTransfer();
            data.Add(DataTransferItem.CreateText(draft.Id));
            await DragDrop.DoDragDropAsync(e, data, DragDropEffects.Move);
        };
        DragDrop.AddDropHandler(row, (_, e) =>
        {
            var sourceId = e.DataTransfer.TryGetText();
            if (!string.IsNullOrEmpty(sourceId))
            {
                ReorderDraft(sourceId, draft);
                e.DragEffects = DragDropEffects.Move;
                e.Handled = true;
            }
        });
        DragDrop.AddDragOverHandler(row, (_, e) =>
        {
            e.DragEffects = e.DataTransfer.Formats.Contains(DataFormat.Text)
                ? DragDropEffects.Move
                : DragDropEffects.None;
            e.Handled = true;
        });
    }

    private void ReorderDraft(string sourceId, DataSourceDraft target)
    {
        var source = _drafts.FirstOrDefault(draft => draft.Id.Equals(sourceId, StringComparison.OrdinalIgnoreCase));
        if (source is null || ReferenceEquals(source, target))
        {
            return;
        }

        CaptureCurrent();
        var sourceIndex = _drafts.IndexOf(source);
        var targetIndex = _drafts.IndexOf(target);
        _drafts.RemoveAt(sourceIndex);
        var insertAt = targetIndex > sourceIndex ? targetIndex - 1 : targetIndex;
        _drafts.Insert(insertAt, source);
        RenderDraftList();
    }

    private static Control Badge(string text, IBrush brush) => new Border
    {
        Padding = new Thickness(8, 4),
        CornerRadius = new CornerRadius(4),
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
