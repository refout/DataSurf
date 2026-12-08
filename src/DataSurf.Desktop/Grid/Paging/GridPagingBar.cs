using System.Globalization;
using Avalonia.Controls;
using Avalonia.Layout;
using DataSurf.Core.Results;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.Paging;

/// <summary>
/// 结果网格右下角行数药丸，对齐 DataGrip 2026.3 实拍：常显三段结构
/// 「数字+行」「▾」「⋮」。▾ 挂每页条数与分页位置选项；⋮ 挂分页相关动作。
/// 只经事件对外通信，不直接读取网格私有状态；行数、每页行数与默认值由网格经属性灌入。
/// </summary>
internal sealed class GridPagingBar : UserControl
{
    private readonly TextBlock _rowCountText;
    private readonly Button _dropdownButton;
    private readonly Button _overflowButton;
    private readonly StackPanel _segments;

    /// <summary>选中新的每页行数（0 = All 不分页）。</summary>
    public event Action<int>? PageSizeChanged;

    /// <summary>请求把当前每页行数写成新的全局默认。</summary>
    public event Action<int>? ChangeDefaultRequested;

    /// <summary>向 ▾ 浮层追加分页位置项；由网格装配既有落点/隐藏菜单，药丸不维护第二套位置状态。</summary>
    public event Action<MenuFlyout>? PositionOptionsRequested;

    /// <summary>向 ⋮ 浮层追加溢出动作项；无订阅或无项时不弹空菜单。</summary>
    public event Action<MenuFlyout>? OverflowOptionsRequested;

    /// <summary>当前结果集行数；只驱动第一段文本，不参与分页状态。</summary>
    public int RowCount { get; set; }

    /// <summary>当前每页行数；0 表示 All。</summary>
    public int PageSize { get; set; }

    /// <summary>全局默认每页行数，用于 Change Default 菜单项文案。</summary>
    public int DefaultPageSize { get; set; }

    /// <summary>第一段：行数文本。</summary>
    internal TextBlock RowCountText => _rowCountText;

    /// <summary>第二段：▾ 下拉按钮。</summary>
    internal Button DropdownButton => _dropdownButton;

    /// <summary>第三段：⋮ 溢出菜单按钮。</summary>
    internal Button OverflowButton => _overflowButton;

    /// <summary>三段承载面板；顺序固定为文本、▾、分隔竖线、⋮。</summary>
    internal StackPanel Segments => _segments;

    public GridPagingBar()
    {
        _rowCountText = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = Palette.Muted,
        };

        _dropdownButton = new Button
        {
            Content = "▾",
            VerticalAlignment = VerticalAlignment.Center,
        };
        _dropdownButton.Click += (_, _) => BuildDropdownFlyout().ShowAt(_dropdownButton);

        _overflowButton = new Button
        {
            Content = "⋮",
            VerticalAlignment = VerticalAlignment.Center,
        };
        _overflowButton.Click += (_, _) => OpenOverflowFlyout();

        // TODO(rowpill): 分隔竖线的高宽与段间距待 100% 网格基线实拍后定值；
        // 依据：zoom-measure-20261208.md §3.5，100% 基线缺失，不反推像素。
        var divider = new Border
        {
            Width = 1,
            Background = Palette.Border,
            VerticalAlignment = VerticalAlignment.Center,
        };

        _segments = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { _rowCountText, _dropdownButton, divider, _overflowButton },
        };

        // TODO(rowpill): 药丸宽高、内边距、圆角、段间距与字号待 100% 网格基线实拍后定值。
        // 依据：artifacts/parity-diff/zoom-measure-20261208.md §3.5 —— 100% 基线未拍到网格，
        // 150%/200% 实测比值不得反推；等比缩放换算留给 IDE 缩放线统一处理，本线不写像素常量。
        Content = new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            Child = _segments,
        };

        Refresh();
    }

    /// <summary>外部状态变化后刷新药丸行数文本。</summary>
    public void Refresh()
    {
        _rowCountText.Text = Ui.T("Grid Row Pill", RowCount.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>构建 ▾ 浮层：更改页面大小分组标题 + 每页条数预设 / All / 自定义 / 设为默认，再追加网格装配的位置项。</summary>
    internal MenuFlyout BuildDropdownFlyout()
    {
        var flyout = new MenuFlyout();
        flyout.Items.Add(new MenuItem { Header = Ui.T("Grid Change Page Size"), IsEnabled = false });
        foreach (var preset in GridPageSize.Presets)
        {
            var captured = preset;
            var item = new MenuItem
            {
                Header = (PageSize == captured ? "✓ " : string.Empty) + ButtonText(captured),
            };
            item.Click += (_, _) => PageSizeChanged?.Invoke(captured);
            flyout.Items.Add(item);
        }

        var all = new MenuItem
        {
            Header = (PageSize == GridPageSize.All ? "✓ " : string.Empty) + Ui.T("Grid Page Size All"),
        };
        all.Click += (_, _) => PageSizeChanged?.Invoke(GridPageSize.All);
        flyout.Items.Add(all);

        var custom = new MenuItem { Header = Ui.T("Grid Page Size Custom") };
        custom.Click += (_, _) => _ = OpenCustomAsync();
        flyout.Items.Add(custom);

        flyout.Items.Add(new Separator());
        var changeDefault = new MenuItem
        {
            Header = Ui.T("Grid Page Size Change Default", DefaultPageSize),
        };
        changeDefault.Click += (_, _) => ChangeDefaultRequested?.Invoke(PageSize);
        flyout.Items.Add(changeDefault);

        PositionOptionsRequested?.Invoke(flyout);
        return flyout;
    }

    /// <summary>构建 ⋮ 浮层；无动作项时返回空浮层，点击不弹层，不造空菜单占位。</summary>
    internal MenuFlyout BuildOverflowFlyout()
    {
        var flyout = new MenuFlyout();
        OverflowOptionsRequested?.Invoke(flyout);
        return flyout;
    }

    private void OpenOverflowFlyout()
    {
        var flyout = BuildOverflowFlyout();
        if (flyout.Items.Count == 0)
        {
            return;
        }

        flyout.ShowAt(_overflowButton);
    }

    private async Task OpenCustomAsync()
    {
        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null)
        {
            return;
        }

        var size = await GridPageSizeDialog.ShowAsync(owner, PageSize);
        if (size is not null)
        {
            PageSizeChanged?.Invoke(size.Value);
        }
    }

    private static string ButtonText(int size) =>
        size == GridPageSize.All ? Ui.T("Grid Page Size All") : size.ToString(CultureInfo.InvariantCulture);
}
