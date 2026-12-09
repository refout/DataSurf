using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Grid.Paging;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.View;

/// <summary>悬浮分页条停靠位置，对标 DataGrip 结果集底部浮动分页器的四个落点。</summary>
public enum FloatingPagingDock
{
    /// <summary>挂在编辑器工具栏（结果区顶部工具行）。</summary>
    EditorToolbar,

    /// <summary>网格左下。</summary>
    GridLeft,

    /// <summary>网格底部居中。</summary>
    GridCenter,

    /// <summary>网格右下。</summary>
    GridRight,
}

internal sealed partial class ResultGridView
{
    private Border? _pagingBar;
    private StackPanel? _pagingCluster;
    private TextBlock? _pagingStatus;
    private FloatingPagingDock _pagingDock = DefaultPagingDock;
    private bool _pagingEnabled = true;
    private GridPagingBar? _rowCountPill;
    private Button? _firstPageButton;
    private Button? _previousPageButton;
    private Button? _nextPageButton;
    private Button? _lastPageButton;
    private Button? _reloadPageButton;
    private Button? _customizeButton;
    private Border? _pagingToolbarStrip;
    private StackPanel? _pagingToolbarHost;
    private Panel? _pagingOverlayHost;

    /// <summary>当前悬浮分页条停靠位置。</summary>
    public FloatingPagingDock PagingDock => _pagingDock;

    /// <summary>悬浮分页条当前是否可见（可整体禁用）。</summary>
    public bool PagingBarEnabled => _pagingEnabled;

    /// <summary>把悬浮分页条挂到网格覆盖层；构造期调用一次。</summary>
    private void AttachPagingBar(Panel host)
    {
        _pagingOverlayHost = host;
        _firstPageButton = MakeNavButton("chevron-double-left", Ui.T("First Page"), () => GoToPageAction(1));
        _previousPageButton = MakeNavButton("chevron-left", Ui.T("Previous Page"), () => GoToPageAction(CurrentPage - 1));
        _nextPageButton = MakeNavButton("chevron-right", Ui.T("Next Page"), () => GoToPageAction(CurrentPage + 1));
        _lastPageButton = MakeNavButton("chevron-double-right", Ui.T("Last Page"), () => GoToPageAction(PageCount));
        _reloadPageButton = MakeNavButton("refresh", Ui.T("Grid Paging Reload"), () => ReloadRequested?.Invoke());

        _pagingStatus = new TextBlock
        {
            FontFamily = MonoFamily,
            FontSize = 11,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
        };

        _customizeButton = new Button { Content = Icons.View("settings", 16, Palette.Muted), MinWidth = 28, MinHeight = 26 };
        _customizeButton.Click += (_, _) => OpenPagingCustomizeFlyout(_customizeButton);

        // 整页悬浮分页条：首 / 上 / 状态 / 下 / 末 / 重载 / 自定义。
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Children =
            {
                _firstPageButton,
                _previousPageButton,
                _pagingStatus,
                _nextPageButton,
                _lastPageButton,
                _reloadPageButton,
                _customizeButton,
            },
        };

        _pagingBar = new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 3),
            Child = row,
        };

        // 右下角三段药丸：「数字+行」「▾」「⋮」。每页条数与位置选项复用既有事件，不另起第二套状态。
        _rowCountPill = new GridPagingBar
        {
            PageSize = PageSize,
            DefaultPageSize = DefaultPageSize,
        };
        _rowCountPill.PageSizeChanged += ApplyPageSize;
        _rowCountPill.ChangeDefaultRequested += size => ChangeDefaultPageSizeRequested?.Invoke(size);
        _rowCountPill.PositionOptionsRequested += AppendPagingOptions;
        _rowCountPill.OverflowOptionsRequested += AppendRowCountActions;
        _rowCountPill.HorizontalAlignment = HorizontalAlignment.Left;
        _rowCountPill.VerticalAlignment = VerticalAlignment.Center;
        _rowCountPill.Margin = new Thickness(0);

        // 导航条与行数药丸是同一整簇：同一水平行、右端对齐，避免一拨居中一拨靠右。
        _pagingCluster = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 16, 16),
            Children = { _pagingBar, _rowCountPill },
        };
        host.Children.Add(_pagingCluster);

        ApplyPagingBarLayout();
        RefreshPagingStatus();
        RefreshRowCountPill();
    }

    /// <summary>药丸 ▾ 浮层的分页选项：分页开关 + 落点/隐藏项。</summary>
    private void AppendPagingOptions(MenuFlyout flyout)
    {
        var toggle = new MenuItem
        {
            Header = (_pagingEnabled ? "✓ " : string.Empty) + Ui.T("Grid Show Pagination"),
        };
        toggle.Click += (_, _) => TogglePagingBar();
        flyout.Items.Add(toggle);
        flyout.Items.Add(new Separator());
        AppendPagingPositionItems(flyout);
    }

    /// <summary>向药丸 ▾ 浮层追加分页位置项：四个落点 + 隐藏悬浮条，状态走既有 <see cref="MoveFloatingPaging"/> / <see cref="DisableFloatingToolbar"/>。</summary>
    private void AppendPagingPositionItems(MenuFlyout flyout)
    {
        foreach (var dock in new[]
        {
            FloatingPagingDock.EditorToolbar,
            FloatingPagingDock.GridLeft,
            FloatingPagingDock.GridCenter,
            FloatingPagingDock.GridRight,
        })
        {
            var captured = dock;
            var item = new MenuItem
            {
                Header = (dock == _pagingDock ? "✓ " : string.Empty) + PagingDockText(dock),
            };
            item.Click += (_, _) => MoveFloatingPaging(captured);
            flyout.Items.Add(item);
        }

        flyout.Items.Add(new Separator());
        var hide = new MenuItem { Header = Ui.T("Grid Floating Bar Hide") };
        hide.Click += (_, _) => DisableFloatingToolbar();
        flyout.Items.Add(hide);
    }

    /// <summary>向药丸 ⋮ 浮层追加行计数相关动作：复制行计数、跳到首行、跳到末行。</summary>
    private void AppendRowCountActions(MenuFlyout flyout)
    {
        var copyCount = new MenuItem { Header = Ui.T("Grid Row Count Copy Count") };
        copyCount.Click += (_, _) => _ = CopyTextAsync(Ui.T("Grid Row Count Text", VisibleRowCount));
        var firstRow = new MenuItem { Header = Ui.T("Grid Row Count Go To First") };
        firstRow.Click += (_, _) => GoToEdgeRow(last: false);
        var lastRow = new MenuItem { Header = Ui.T("Grid Row Count Go To Last") };
        lastRow.Click += (_, _) => GoToEdgeRow(last: true);
        flyout.Items.Add(copyCount);
        flyout.Items.Add(firstRow);
        flyout.Items.Add(lastRow);
    }

    /// <summary>按当前可见行数刷新右下药丸第一段文本；行数随筛选/分页实时变化。</summary>
    internal void RefreshRowCountPill()
    {
        if (_rowCountPill is not null)
        {
            _rowCountPill.RowCount = VisibleRowCount;
            _rowCountPill.Refresh();
        }
    }

    /// <summary>构造分页导航按钮；图标按语义名走 FluentIcons，标题同时进 ToolTip 与无障碍名。</summary>
    private Button MakeNavButton(string iconName, string title, Action onClick)
    {
        var button = new Button
        {
            Content = Icons.View(iconName, 16, Palette.Muted),
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(button, title);
        AutomationProperties.SetName(button, title);
        button.Click += (_, _) => onClick();
        return button;
    }

    /// <summary>导航动作：1-based 页码跳转，成功后刷新状态文本与按钮置灰。</summary>
    private void GoToPageAction(int page)
    {
        if (GoToPage(page))
        {
            RefreshPagingStatus();
            RefreshPagingNavigation();
        }
    }

    /// <summary>按当前页 / 总页数刷新首末上下按钮启用态；不可用走 IsEnabled 置灰，不放假控件。</summary>
    private void RefreshPagingNavigation()
    {
        var canMoveBack = CurrentPage > 1;
        var canMoveForward = CurrentPage < PageCount;
        if (_firstPageButton is not null)
        {
            _firstPageButton.IsEnabled = canMoveBack;
        }

        if (_previousPageButton is not null)
        {
            _previousPageButton.IsEnabled = canMoveBack;
        }

        if (_nextPageButton is not null)
        {
            _nextPageButton.IsEnabled = canMoveForward;
        }

        if (_lastPageButton is not null)
        {
            _lastPageButton.IsEnabled = canMoveForward;
        }
    }

    /// <summary>Console.TableResult.ShowPaginationAction：显示/隐藏整条分页条；右下角药丸按现有口径保留可见。</summary>
    public void TogglePagingBar()
    {
        _pagingEnabled = !_pagingEnabled;
        ApplyPagingBarLayout();
        RefreshPagingStatus();
    }

    /// <summary>自检：回读首 / 上 / 下 / 末 / 重载导航按钮，供无头测试核对置灰态与事件。</summary>
    internal (Button? First, Button? Previous, Button? Next, Button? Last, Button? Reload) PagingNavigationButtonsForTest =>
        (_firstPageButton, _previousPageButton, _nextPageButton, _lastPageButton, _reloadPageButton);

    /// <summary>自检：回读分页条自定义（齿轮）按钮，供无头测试核对图标装配。</summary>
    internal Button? PagingCustomizeButtonForTest => _customizeButton;

    /// <summary>自检：分页条当前是否可见（药丸不在其内，单独保留）。</summary>
    internal bool PagingBarVisibleForTest => _pagingBar?.IsVisible == true;

    /// <summary>自检：回读导航条容器，供无头测试核对其与药丸同属整簇。</summary>
    internal Border? PagingBarForTest => _pagingBar;

    /// <summary>自检：回读右下药丸行数文本。</summary>
    internal string RowCountPillText => _rowCountPill?.RowCountText.Text ?? string.Empty;

    /// <summary>自检：回读右下药丸控件，供无头测试核对三段结构与浮层装配。</summary>
    internal GridPagingBar? RowCountPillForTest => _rowCountPill;

    /// <summary>自检：回读导航条与药丸所在的整簇容器，供无头测试核对对齐、边距与同父装配。</summary>
    internal StackPanel? PagingClusterForTest => _pagingCluster;

    /// <summary>自检：回读分页页码状态文本块，供无头测试核对其归属整簇。</summary>
    internal TextBlock? PagingStatusForTest => _pagingStatus;

    /// <summary>Console.TableResult.MoveGridFloatingPaging.*：把悬浮分页条移到指定落点并恢复显示。</summary>
    public void MoveFloatingPaging(FloatingPagingDock dock)
    {
        _pagingDock = dock;
        _pagingEnabled = true;
        ApplyPagingBarLayout();
        RefreshPagingStatus();
        StatusRequested?.Invoke(Ui.T("Grid Floating Bar Dock Status", PagingDockText(dock)));
    }

    /// <summary>Console.TableResult.DisableGridFloatingToolbar：整体隐藏悬浮分页条。</summary>
    public void DisableFloatingToolbar()
    {
        _pagingEnabled = false;
        ApplyPagingBarLayout();
        StatusRequested?.Invoke(Ui.T("Grid Floating Bar Hidden Status"));
    }

    /// <summary>Console.TableResult.CustomizeGridFloatingToolbar：恢复分页条并打开落点/显隐自定义浮层。</summary>
    public void CustomizeFloatingToolbar()
    {
        _pagingEnabled = true;
        ApplyPagingBarLayout();
        if (_pagingBar is not null)
        {
            OpenPagingCustomizeFlyout(_pagingBar);
        }

        StatusRequested?.Invoke(Ui.T("Grid Floating Bar Customize Status"));
    }

    private void OpenPagingCustomizeFlyout(Control anchor)
    {
        var flyout = new MenuFlyout();
        AppendPagingPositionItems(flyout);
        flyout.ShowAt(anchor);
    }

    private void ApplyPagingBarLayout()
    {
        if (_pagingBar is null || _pagingCluster is null)
        {
            return;
        }

        _pagingBar.IsVisible = _pagingEnabled;
        ReparentPagingBar();
        switch (_pagingDock)
        {
            case FloatingPagingDock.EditorToolbar:
                // 工具条落点：导航条进顶部工具条承载条，整簇只保留行数药丸贴右下。
                _pagingCluster.HorizontalAlignment = HorizontalAlignment.Right;
                _pagingCluster.VerticalAlignment = VerticalAlignment.Bottom;
                _pagingCluster.Margin = new Thickness(0, 0, 16, 16);
                break;
            case FloatingPagingDock.GridCenter:
                _pagingCluster.HorizontalAlignment = HorizontalAlignment.Center;
                _pagingCluster.VerticalAlignment = VerticalAlignment.Bottom;
                _pagingCluster.Margin = new Thickness(0, 0, 0, 16);
                break;
            case FloatingPagingDock.GridRight:
                _pagingCluster.HorizontalAlignment = HorizontalAlignment.Right;
                _pagingCluster.VerticalAlignment = VerticalAlignment.Bottom;
                _pagingCluster.Margin = new Thickness(0, 0, 16, 16);
                break;
            default:
                _pagingCluster.HorizontalAlignment = HorizontalAlignment.Left;
                _pagingCluster.VerticalAlignment = VerticalAlignment.Bottom;
                _pagingCluster.Margin = new Thickness(16, 0, 0, 16);
                break;
        }
    }

    /// <summary>构建数据编辑器工具条区的分页条承载条；仅落点为编辑器工具栏时显示。</summary>
    private Border BuildPagingToolbarStrip()
    {
        _pagingToolbarHost = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Margin = new Thickness(8, 2),
        };
        _pagingToolbarStrip = new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = _pagingToolbarHost,
            IsVisible = false,
        };
        return _pagingToolbarStrip;
    }

    /// <summary>按落点把分页条挂到浮层覆盖层或工具条承载条；切换父容器前先摘除旧父级。</summary>
    private void ReparentPagingBar()
    {
        if (_pagingBar is null)
        {
            return;
        }

        var inToolbar = _pagingDock == FloatingPagingDock.EditorToolbar;
        var target = inToolbar ? (Panel?)_pagingToolbarHost : _pagingCluster;
        if (target is null)
        {
            return;
        }

        if (_pagingBar.Parent is Panel oldParent && !ReferenceEquals(oldParent, target))
        {
            oldParent.Children.Remove(_pagingBar);
        }

        if (_pagingBar.Parent is null)
        {
            target.Children.Add(_pagingBar);
        }

        if (_pagingToolbarStrip is not null)
        {
            _pagingToolbarStrip.IsVisible = inToolbar;
        }
    }

    private void RefreshPagingStatus()
    {
        if (_pagingStatus is not null)
        {
            _pagingStatus.Text = PageStatus();
        }

        RefreshPagingNavigation();
    }

    private static string PagingDockText(FloatingPagingDock dock) => dock switch
    {
        FloatingPagingDock.EditorToolbar => Ui.T("Grid Floating Bar Dock Editor Toolbar"),
        FloatingPagingDock.GridCenter => Ui.T("Grid Floating Bar Dock Grid Center"),
        FloatingPagingDock.GridRight => Ui.T("Grid Floating Bar Dock Grid Right"),
        _ => Ui.T("Grid Floating Bar Dock Grid Left"),
    };

    /// <summary>自检：回读停靠位置、显隐、对齐方式与承载容器（工具栏条 / 浮层覆盖层）。</summary>
    internal string DebugPagingBarState()
    {
        var align = _pagingCluster is null ? "none" : _pagingCluster.HorizontalAlignment.ToString();
        var mount = ReferenceEquals(_pagingBar?.Parent, _pagingToolbarHost) ? "toolbar" : "overlay";
        return "dock=" + _pagingDock + " enabled=" + (_pagingEnabled ? 1 : 0) + " align=" + align + " mount=" + mount;
    }
}
