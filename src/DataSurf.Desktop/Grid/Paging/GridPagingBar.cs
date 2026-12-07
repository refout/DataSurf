using System.Globalization;
using Avalonia.Controls;
using Avalonia.Layout;
using DataSurf.Core.Results;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.Paging;

/// <summary>
/// 结果网格分页条上的「每页行数」选择器：预设 / All / Custom… 与 Change Default 菜单项。
/// 只经事件对外通信，不直接读取网格私有状态；当前值与默认值由网格经属性灌入。
/// </summary>
internal sealed class GridPagingBar : UserControl
{
    private readonly Button _button;

    /// <summary>选中新的每页行数（0 = All 不分页）。</summary>
    public event Action<int>? PageSizeChanged;

    /// <summary>请求把当前每页行数写成新的全局默认。</summary>
    public event Action<int>? ChangeDefaultRequested;

    /// <summary>当前每页行数；0 表示 All。</summary>
    public int PageSize { get; set; }

    /// <summary>全局默认每页行数，用于 Change Default 菜单项文案。</summary>
    public int DefaultPageSize { get; set; }

    public GridPagingBar()
    {
        _button = new Button
        {
            MinWidth = 56,
            MinHeight = 26,
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _button.Click += (_, _) => OpenFlyout(_button);
        Content = _button;
        Refresh();
    }

    /// <summary>外部状态变化后刷新按钮文案。</summary>
    public void Refresh()
    {
        _button.Content = ButtonText(PageSize);
    }

    private void OpenFlyout(Control anchor)
    {
        var flyout = new MenuFlyout();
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

        flyout.ShowAt(anchor);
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
