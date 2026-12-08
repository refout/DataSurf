using Avalonia;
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
    private TextBlock? _pagingStatus;
    private FloatingPagingDock _pagingDock = DefaultPagingDock;
    private bool _pagingEnabled = true;
    private GridPagingBar? _rowCountPill;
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
        var prev = new Button { Content = "‹", MinWidth = 28, MinHeight = 26, FontSize = 12 };
        prev.Click += (_, _) =>
        {
            if (GoToPage(CurrentPage - 1))
            {
                RefreshPagingStatus();
            }
        };

        var next = new Button { Content = "›", MinWidth = 28, MinHeight = 26, FontSize = 12 };
        next.Click += (_, _) =>
        {
            if (GoToPage(CurrentPage + 1))
            {
                RefreshPagingStatus();
            }
        };

        _pagingStatus = new TextBlock
        {
            FontFamily = MonoFamily,
            FontSize = 11,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

        var customize = new Button { Content = "⚙", MinWidth = 28, MinHeight = 26, FontSize = 12 };
        customize.Click += (_, _) => OpenPagingCustomizeFlyout(customize);

        // 整页悬浮分页条（prev / 状态 / next / 自定义）属待实拍范围，本线不改其构成。
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Children = { prev, _pagingStatus, next, customize },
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

        host.Children.Add(_pagingBar);

        // 右下角三段药丸：「数字+行」「▾」「⋮」。每页条数与位置选项复用既有事件，不另起第二套状态。
        _rowCountPill = new GridPagingBar
        {
            PageSize = PageSize,
            DefaultPageSize = DefaultPageSize,
        };
        _rowCountPill.PageSizeChanged += ApplyPageSize;
        _rowCountPill.ChangeDefaultRequested += size => ChangeDefaultPageSizeRequested?.Invoke(size);
        _rowCountPill.PositionOptionsRequested += AppendPagingPositionItems;
        _rowCountPill.OverflowOptionsRequested += AppendRowCountActions;
        _rowCountPill.HorizontalAlignment = HorizontalAlignment.Right;
        _rowCountPill.VerticalAlignment = VerticalAlignment.Bottom;
        _rowCountPill.Margin = new Thickness(0, 0, 8, 8);
        host.Children.Add(_rowCountPill);

        ApplyPagingBarLayout();
        RefreshPagingStatus();
        RefreshRowCountPill();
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

    /// <summary>自检：回读右下药丸行数文本。</summary>
    internal string RowCountPillText => _rowCountPill?.RowCountText.Text ?? string.Empty;

    /// <summary>自检：回读右下药丸控件，供无头测试核对三段结构与浮层装配。</summary>
    internal GridPagingBar? RowCountPillForTest => _rowCountPill;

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
        if (_pagingBar is null)
        {
            return;
        }

        _pagingBar.IsVisible = _pagingEnabled;
        ReparentPagingBar();
        switch (_pagingDock)
        {
            case FloatingPagingDock.EditorToolbar:
                _pagingBar.VerticalAlignment = VerticalAlignment.Center;
                _pagingBar.HorizontalAlignment = HorizontalAlignment.Left;
                _pagingBar.Margin = new Thickness(0);
                break;
            case FloatingPagingDock.GridCenter:
                _pagingBar.VerticalAlignment = VerticalAlignment.Bottom;
                _pagingBar.HorizontalAlignment = HorizontalAlignment.Center;
                _pagingBar.Margin = new Thickness(0, 0, 0, 8);
                break;
            case FloatingPagingDock.GridRight:
                _pagingBar.VerticalAlignment = VerticalAlignment.Bottom;
                _pagingBar.HorizontalAlignment = HorizontalAlignment.Right;
                _pagingBar.Margin = new Thickness(0, 0, 8, 8);
                break;
            default:
                _pagingBar.VerticalAlignment = VerticalAlignment.Bottom;
                _pagingBar.HorizontalAlignment = HorizontalAlignment.Left;
                _pagingBar.Margin = new Thickness(8, 0, 0, 8);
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
        var target = inToolbar ? (Panel?)_pagingToolbarHost : _pagingOverlayHost;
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
        var align = _pagingBar is null ? "none" : _pagingBar.HorizontalAlignment.ToString();
        var mount = ReferenceEquals(_pagingBar?.Parent, _pagingToolbarHost) ? "toolbar" : "overlay";
        return "dock=" + _pagingDock + " enabled=" + (_pagingEnabled ? 1 : 0) + " align=" + align + " mount=" + mount;
    }
}
