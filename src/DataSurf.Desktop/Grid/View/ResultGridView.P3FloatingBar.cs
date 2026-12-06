using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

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
    private FloatingPagingDock _pagingDock = FloatingPagingDock.GridLeft;
    private bool _pagingEnabled = true;

    /// <summary>当前悬浮分页条停靠位置。</summary>
    public FloatingPagingDock PagingDock => _pagingDock;

    /// <summary>悬浮分页条当前是否可见（可整体禁用）。</summary>
    public bool PagingBarEnabled => _pagingEnabled;

    /// <summary>把悬浮分页条挂到网格覆盖层；构造期调用一次。</summary>
    private void AttachPagingBar(Panel host)
    {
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
        ApplyPagingBarLayout();
        RefreshPagingStatus();
    }

    /// <summary>Console.TableResult.MoveGridFloatingPaging.*：把悬浮分页条移到指定落点并恢复显示。</summary>
    public void MoveFloatingPaging(FloatingPagingDock dock)
    {
        _pagingDock = dock;
        _pagingEnabled = true;
        ApplyPagingBarLayout();
        RefreshPagingStatus();
        StatusRequested?.Invoke("悬浮分页条：" + PagingDockText(dock));
    }

    /// <summary>Console.TableResult.DisableGridFloatingToolbar：整体隐藏悬浮分页条。</summary>
    public void DisableFloatingToolbar()
    {
        _pagingEnabled = false;
        ApplyPagingBarLayout();
        StatusRequested?.Invoke("已隐藏悬浮分页条；可通过“自定义悬浮分页条”恢复");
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

        StatusRequested?.Invoke("自定义悬浮分页条：选择停靠位置或隐藏");
    }

    private void OpenPagingCustomizeFlyout(Control anchor)
    {
        var flyout = new MenuFlyout();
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
        var hide = new MenuItem { Header = "隐藏悬浮分页条" };
        hide.Click += (_, _) => DisableFloatingToolbar();
        flyout.Items.Add(hide);

        flyout.ShowAt(anchor);
    }

    private void ApplyPagingBarLayout()
    {
        if (_pagingBar is null)
        {
            return;
        }

        _pagingBar.IsVisible = _pagingEnabled;
        switch (_pagingDock)
        {
            case FloatingPagingDock.EditorToolbar:
                _pagingBar.VerticalAlignment = VerticalAlignment.Top;
                _pagingBar.HorizontalAlignment = HorizontalAlignment.Stretch;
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

    private void RefreshPagingStatus()
    {
        if (_pagingStatus is not null)
        {
            _pagingStatus.Text = PageStatus();
        }
    }

    private static string PagingDockText(FloatingPagingDock dock) => dock switch
    {
        FloatingPagingDock.EditorToolbar => "编辑器工具栏",
        FloatingPagingDock.GridCenter => "网格居中",
        FloatingPagingDock.GridRight => "网格右侧",
        _ => "网格左侧",
    };

    /// <summary>自检：回读停靠位置、显隐与对齐方式。</summary>
    internal string DebugPagingBarState()
    {
        var align = _pagingBar is null ? "none" : _pagingBar.HorizontalAlignment.ToString();
        return "dock=" + _pagingDock + " enabled=" + (_pagingEnabled ? 1 : 0) + " align=" + align;
    }
}
