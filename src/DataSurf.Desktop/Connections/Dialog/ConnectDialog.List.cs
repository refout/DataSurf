using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>
/// 左侧数据源栏：45px 图标窄栏 + 248px 数据源列表（对标 DataGrip 2026.3）。
/// 草稿按数据库类型分组，行内带颜色点与徽标；新增/复制/删除作用于当前选中草稿。
/// </summary>
internal sealed partial class ConnectDialog : Window
{
    private readonly Avalonia.Controls.Grid _draftListHost = new()
    {
        Width = ConnectDialogParity.ListPanelWidth,
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };
    private readonly Panel _emptyState = new();
    private Button? _addDraftButton;
    private Button? _duplicateDraftButton;
    private Button? _deleteDraftButton;
    private readonly HashSet<string> _collapsedGroups = new(StringComparer.OrdinalIgnoreCase);

    private Control BuildLeftAssembly()
    {
        var rail = BuildRail();
        var list = BuildListPanel();

        var grid = new Avalonia.Controls.Grid
        {
            // 截图量测：图标栏 45、列表 248（对照表附录 D）；源码为动态 preferred width，无常量。
            ColumnDefinitions = new ColumnDefinitions(ConnectDialogParity.RailWidth + "," + ConnectDialogParity.ListPanelWidth),
        };
        Avalonia.Controls.Grid.SetColumn(rail, 0);
        grid.Children.Add(rail);
        Avalonia.Controls.Grid.SetColumn(list, 1);
        grid.Children.Add(list);
        return grid;
    }

    private static StackPanel BuildRail()
    {
        var rail = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Spacing = 4,
            Width = ConnectDialogParity.RailWidth,
            Margin = new Thickness(0, 8, 0, 8),
            Background = Palette.SurfaceAlt,
        };
        // 对标参考图窄栏：数据源 / 用户 / 目录 / 表 / 运行时五类入口；当前版本仅数据源入口可用。
        foreach (var icon in new[] { "database", "users", "folder", "table", "terminal" })
        {
            rail.Children.Add(new Button
            {
                Content = Icons.View(icon, 16, Palette.Muted),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                MinWidth = 32,
                Height = 32,
                Padding = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Center,
            });
        }

        return rail;
    }

    private Control BuildListPanel()
    {
        _addDraftButton = BuildRailToolButton("plus", Ui.T("New"), AddDraft);
        _duplicateDraftButton = BuildRailToolButton("copy", Ui.T("Copy"), DuplicateDraft);
        _deleteDraftButton = BuildRailToolButton("trash", Ui.T("Delete"), DeleteDraft);
        var settings = BuildRailToolButton("settings", Ui.T("Settings"), () => { });
        var external = BuildRailToolButton("link", Ui.T("Open"), () => { });

        var toolbar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Margin = new Thickness(8, 6, 8, 6),
            Children = { _addDraftButton, _duplicateDraftButton, _deleteDraftButton, settings, external },
        };

        var headerLabel = new TextBlock
        {
            Text = Ui.T("Connect Dialog Data Source"),
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.Text,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var back = BuildRailToolButton("chevron-right", Ui.T("Back"), () => { });
        var forward = BuildRailToolButton("chevron-right", Ui.T("Forward"), () => { });
        var header = new DockPanel { Margin = new Thickness(8, 8, 8, 4) };
        DockPanel.SetDock(forward, Dock.Right);
        DockPanel.SetDock(back, Dock.Right);
        header.Children.Add(forward);
        header.Children.Add(back);
        header.Children.Add(headerLabel);

        var emptyHint = new TextBlock
        {
            Text = Ui.T("Schemas Empty"),
            FontSize = 12,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(12, 16, 12, 8),
        };
        var emptyAdd = new Button { Content = Ui.T("New"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(12, 0, 12, 0) };
        emptyAdd.Click += (_, _) => AddDraft();
        _emptyState.Children.Add(emptyHint);
        _emptyState.Children.Add(emptyAdd);

        var scroll = new ScrollViewer
        {
            Content = _draftListHost,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };

        var problems = new TextBlock
        {
            Text = Ui.T("Problems"),
            FontSize = 12,
            Foreground = Palette.Faint,
            Margin = new Thickness(12, 8, 12, 8),
        };

        var panel = new DockPanel { HorizontalAlignment = HorizontalAlignment.Stretch };
        DockPanel.SetDock(header, Dock.Top);
        panel.Children.Add(header);
        DockPanel.SetDock(toolbar, Dock.Top);
        panel.Children.Add(toolbar);
        DockPanel.SetDock(problems, Dock.Bottom);
        panel.Children.Add(problems);
        panel.Children.Add(scroll);
        panel.Children.Add(_emptyState);
        return panel;
    }

    private static Button BuildRailToolButton(string icon, string tooltip, Action onClick)
    {
        var button = new Button
        {
            Content = Icons.View(icon, 16, Palette.Muted),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            MinWidth = 32,
            Height = 28,
            Padding = new Thickness(0),
        };
        ToolTip.SetTip(button, tooltip);
        button.Click += (_, _) => onClick();
        return button;
    }

    private void AddDraftChild(Control child)
    {
        var row = _draftListHost.RowDefinitions.Count;
        _draftListHost.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Avalonia.Controls.Grid.SetRow(child, row);
        _draftListHost.Children.Add(child);
    }

    private void RenderDraftList()
    {
        _draftListHost.Children.Clear();
        _emptyState.IsVisible = _drafts.Count == 0;

        foreach (var group in DataSourceGrouping.Group(_drafts))
        {
            var collapsed = _collapsedGroups.Contains(group.Key);
            var header = BuildGroupHeader(group.Key, group.Count(), collapsed);
            AddDraftChild(header);
            if (collapsed)
            {
                continue;
            }

            foreach (var draft in group)
            {
                AddDraftChild(BuildDraftRow(draft));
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
            FontSize = 13,
            Foreground = new SolidColorBrush(ConnectDialogParity.GroupTitleText),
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
            MinHeight = ConnectDialogParity.ListRowHeight,
            Margin = new Thickness(0, 0, 0, 4),
            Padding = new Thickness(12, 2, 12, 2),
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
        var selected = ReferenceEquals(draft, _selectedDraft);
        var displayName = string.IsNullOrWhiteSpace(draft.Profile.Name)
            ? ProviderLabel(draft.Profile.ProviderId)
            : draft.Profile.Name;
        var name = new TextBlock
        {
            Text = displayName,
            FontSize = 13,
            Foreground = selected ? new SolidColorBrush(ConnectDialogParity.SelectionText) : Palette.Text,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MinWidth = 0,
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
        var icon = ProviderBrand.View(draft.Profile.ProviderId, ConnectDialogParity.ListIconSize);
        icon.Margin = new Thickness(0, 0, 8, 0);
        var content = new DockPanel
        {
            LastChildFill = true,
            VerticalAlignment = VerticalAlignment.Center,
        };
        DockPanel.SetDock(icon, Dock.Left);
        content.Children.Add(icon);
        if (dot is not null)
        {
            DockPanel.SetDock(dot, Dock.Right);
            content.Children.Add(dot);
        }

        content.Children.Add(name);

        var line = new DockPanel
        {
            Margin = new Thickness(24, 2, 8, 2),
            Children = { badges, content },
        };
        DockPanel.SetDock(badges, Dock.Right);

        var border = new Border
        {
            MinHeight = ConnectDialogParity.ListRowHeight,
            CornerRadius = new CornerRadius(4),
            Background = selected ? new SolidColorBrush(ConnectDialogParity.SelectionBackground) : Brushes.Transparent,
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
