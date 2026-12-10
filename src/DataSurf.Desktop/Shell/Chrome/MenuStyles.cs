using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Styling;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 菜单（主菜单、上下文菜单、工具条溢出菜单）全局交互态样式。
/// 悬停、按下、禁用、勾选态的背景与前景全部取既有 <see cref="Palette"/> 画刷，不自创色值；
/// 项高 24、左右内边距 8 与 App.axaml 菜单基线保持一致。
/// 状态色通过覆盖 Fluent 主题资源键注入，模板部件按 DynamicResource 消费，
/// 主菜单、弹出上下文菜单与工具条溢出菜单走同一套解析链。
/// 二级子菜单条目与顶层条目走同一套 <see cref="MenuItem"/> 基类布局样式；浮层容器
/// （MenuFlyoutPresenter 与二级弹出 Border）底色 / 边框取既有浮层口径，圆角与投影沿用
/// <see cref="SplitterStyles"/> 浮层常数。
/// </summary>
internal static class MenuStyles
{
    /// <summary>菜单项行高：对齐 DataGrip 下拉项 24px 基线。</summary>
    internal const double ItemHeight = 24.0;

    /// <summary>菜单项左右内边距：标题左缘与快捷键右缘各留 8px。</summary>
    internal const double ItemHorizontalPadding = 8.0;

    /// <summary>浮层容器圆角（DIP）：与既有 QuickDoc / 分割条浮层 4px 口径一致。</summary>
    internal const double OverlayRadius = Tokens.RadiusBrand;

    /// <summary>已挂载布局样式的应用实例；换实例时再挂一次，避免同一实例重复叠加。</summary>
    private static Application? _layoutStyleOwner;

    /// <summary>
    /// 把菜单样式挂到应用样式链与资源字典上。产品在 XAML 加载之后调用一次；
    /// 无头测试在挂载主题之后调用同一注册器，保证两套环境读到同一套画刷。
    /// </summary>
    /// <param name="application">当前应用实例。</param>
    public static void Register(Application application)
    {
        var resources = application.Resources;

        // 常态：透明底，正文前景；快捷键与子菜单箭头用弱化前景。
        Set(resources, "MenuFlyoutItemBackground", Brushes.Transparent);
        Set(resources, "MenuFlyoutItemForeground", Palette.Text);
        Set(resources, "MenuFlyoutItemKeyboardAcceleratorTextForeground", Palette.Muted);
        Set(resources, "MenuFlyoutSubItemChevron", Palette.Muted);

        // 悬停：RowHover 浅底 + TextStrong 前景。
        Set(resources, "MenuFlyoutItemBackgroundPointerOver", Palette.RowHover);
        Set(resources, "MenuFlyoutItemForegroundPointerOver", Palette.TextStrong);
        Set(resources, "MenuFlyoutItemKeyboardAcceleratorTextForegroundPointerOver", Palette.TextStrong);
        Set(resources, "MenuFlyoutSubItemChevronPointerOver", Palette.TextStrong);

        // 按下：RowSelectedUnfocused 柔选底 + TextStrong 前景。
        Set(resources, "MenuFlyoutItemBackgroundPressed", Palette.RowSelectedUnfocused);
        Set(resources, "MenuFlyoutItemForegroundPressed", Palette.TextStrong);
        Set(resources, "MenuFlyoutItemKeyboardAcceleratorTextForegroundPressed", Palette.TextStrong);
        Set(resources, "MenuFlyoutSubItemChevronPressed", Palette.TextStrong);

        // 禁用：透明底，标题弱化前景，快捷键与箭头用更弱的一档前景。
        Set(resources, "MenuFlyoutItemBackgroundDisabled", Brushes.Transparent);
        Set(resources, "MenuFlyoutItemForegroundDisabled", Palette.Muted);
        Set(resources, "MenuFlyoutItemKeyboardAcceleratorTextForegroundDisabled", Palette.Faint);
        Set(resources, "MenuFlyoutSubItemChevronDisabled", Palette.Faint);

        // 浮层容器：底色 SurfaceAlt、边框 Border，与既有 QuickDoc 浮层同一套层级；
        // 顶层 presenter 与二级子菜单弹出 Border 都消费 MenuFlyoutPresenterBackground 资源键。
        Set(resources, "MenuFlyoutPresenterBackground", Palette.SurfaceAlt);
        Set(resources, "MenuFlyoutPresenterBorderBrush", Palette.Border);

        if (!ReferenceEquals(_layoutStyleOwner, application))
        {
            application.Styles.Add(new Style(x => x.OfType<MenuItem>())
            {
                Setters =
                {
                    new Setter(MenuItem.MinHeightProperty, ItemHeight),
                    new Setter(MenuItem.FontSizeProperty, Tokens.FontSmall),
                    new Setter(MenuItem.ForegroundProperty, Palette.Text),
                    new Setter(MenuItem.PaddingProperty, new Thickness(ItemHorizontalPadding, 0)),
                },
            });

            // 浮层容器：1px 边框、4 圆角；投影挂模板根 LayoutRoot Border，常数复用分割条浮层口径
            // （OffsetY=4 / Blur=12 / 黑 A=90）。二级弹出 Border 模板未绑 BoxShadow 属性，
            // 其投影沿用主题默认，见 docs/evidence-menu-submenu.md 边界登记。
            application.Styles.Add(new Style(x => x.OfType<MenuFlyoutPresenter>())
            {
                Setters =
                {
                    new Setter(MenuFlyoutPresenter.BorderThicknessProperty, new Thickness(1)),
                    new Setter(MenuFlyoutPresenter.CornerRadiusProperty, new CornerRadius(OverlayRadius)),
                },
            });
            application.Styles.Add(new Style(
                x => x.OfType<MenuFlyoutPresenter>().Template().OfType<Border>().Name("LayoutRoot"))
            {
                Setters =
                {
                    new Setter(Border.BoxShadowProperty, OverlayShadow()),
                },
            });

            // 二级子菜单弹出 Border（MenuItem 模板内 PART_Popup 的内容 Border）：与顶层 presenter
            // 挂同一套浮层投影，常数复用分割条浮层口径（OffsetY=4 / Blur=12 / 黑 A=90）。
            application.Styles.Add(new Style(
                x => x.OfType<MenuItem>()
                    .Template().OfType<Popup>().Name("PART_Popup")
                    .Descendant().OfType<Border>())
            {
                Setters =
                {
                    new Setter(Border.BoxShadowProperty, OverlayShadow()),
                },
            });
            _layoutStyleOwner = application;
        }
    }

    /// <summary>浮层投影：OffsetY=4 / Blur=12 / 黑 A=90，常数复用 <see cref="SplitterStyles"/>。</summary>
    private static BoxShadows OverlayShadow() =>
        new(new BoxShadow
        {
            OffsetX = 0,
            OffsetY = SplitterStyles.ShadowOffsetY,
            Blur = SplitterStyles.ShadowBlur,
            Color = SplitterStyles.ShadowColor,
        });

    private static void Set(IResourceDictionary resources, string key, IBrush brush) => resources[key] = brush;
}
