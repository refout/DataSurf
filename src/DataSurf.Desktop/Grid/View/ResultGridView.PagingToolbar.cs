using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using DataSurf.Core.Results;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    private Border? _pagingToolbarStrip;
    private StackPanel? _pagingToolbarHost;
    private Panel? _pagingOverlayHost;
    private Button? _pagingSizeButton;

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

    /// <summary>构造期套入静态默认口径：每页行数与落点一并落到当前网格。</summary>
    internal void ApplyPagingDefaults()
    {
        PageSize = DefaultPageSize;
        ApplyPagingPosition();
        RefreshPageSizeButton();
    }

    /// <summary>设置窗 Apply 后只刷新落点；当前网格会话内改过的每页行数保留不动。</summary>
    internal void ApplyPagingPosition()
    {
        _pagingDock = DefaultPagingDock;
        ApplyPagingBarLayout();
    }

    /// <summary>偏好设置位置串 → 落点枚举；非法值回落左下浮动。</summary>
    internal static FloatingPagingDock DockFromSetting(string? position) =>
        (position ?? string.Empty).ToLowerInvariant() switch
        {
            "gridbottom" => FloatingPagingDock.GridCenter,
            "gridright" => FloatingPagingDock.GridRight,
            "editortoolbar" => FloatingPagingDock.EditorToolbar,
            _ => FloatingPagingDock.GridLeft,
        };

    /// <summary>落点枚举 → 偏好设置位置串。</summary>
    internal static string SettingFromDock(FloatingPagingDock dock) => dock switch
    {
        FloatingPagingDock.GridCenter => "gridBottom",
        FloatingPagingDock.GridRight => "gridRight",
        FloatingPagingDock.EditorToolbar => "editorToolbar",
        _ => "gridLeft",
    };

    private Button BuildPageSizeButton()
    {
        _pagingSizeButton = new Button
        {
            MinWidth = 56,
            MinHeight = 26,
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _pagingSizeButton.Click += (_, _) => OpenPageSizeFlyout(_pagingSizeButton);
        RefreshPageSizeButton();
        return _pagingSizeButton;
    }

    private void RefreshPageSizeButton()
    {
        if (_pagingSizeButton is not null)
        {
            _pagingSizeButton.Content = PageSizeButtonText(PageSize);
        }
    }

    private static string PageSizeButtonText(int size) =>
        size == GridPageSize.All ? Ui.T("Grid Page Size All") : size.ToString(CultureInfo.InvariantCulture);

    private void OpenPageSizeFlyout(Control anchor)
    {
        var flyout = new MenuFlyout();
        foreach (var preset in GridPageSize.Presets)
        {
            var captured = preset;
            var item = new MenuItem
            {
                Header = (PageSize == captured ? "✓ " : string.Empty) + PageSizeButtonText(captured),
            };
            item.Click += (_, _) => ApplyPageSize(captured);
            flyout.Items.Add(item);
        }

        var all = new MenuItem
        {
            Header = (PageSize == GridPageSize.All ? "✓ " : string.Empty) + Ui.T("Grid Page Size All"),
        };
        all.Click += (_, _) => ApplyPageSize(GridPageSize.All);
        flyout.Items.Add(all);

        var custom = new MenuItem { Header = Ui.T("Grid Page Size Custom") };
        custom.Click += (_, _) => _ = OpenCustomPageSizeAsync();
        flyout.Items.Add(custom);

        flyout.Items.Add(new Separator());
        var changeDefault = new MenuItem
        {
            Header = Ui.T("Grid Page Size Change Default", DefaultPageSize),
        };
        changeDefault.Click += (_, _) => ChangeDefaultPageSizeRequested?.Invoke(PageSize);
        flyout.Items.Add(changeDefault);

        flyout.ShowAt(anchor);
    }

    private void ApplyPageSize(int size)
    {
        PageSize = size;
        RefreshPagingStatus();
        RefreshPageSizeButton();
    }

    private async Task OpenCustomPageSizeAsync()
    {
        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null)
        {
            return;
        }

        var size = await GridPageSizeDialog.ShowAsync(owner, PageSize);
        if (size is null)
        {
            return;
        }

        ApplyPageSize(size.Value);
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
}
