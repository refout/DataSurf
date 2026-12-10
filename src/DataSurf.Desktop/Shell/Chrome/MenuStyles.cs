using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 菜单（主菜单、上下文菜单、工具条溢出菜单）全局交互态样式。
/// 悬停、按下、禁用、勾选态的背景与前景全部取既有 <see cref="Palette"/> 画刷，不自创色值；
/// 项高 24、左右内边距 8 与 App.axaml 菜单基线保持一致。
/// 状态色通过覆盖 Fluent 主题资源键注入，模板部件按 DynamicResource 消费，
/// 主菜单、弹出上下文菜单与工具条溢出菜单走同一套解析链。
/// </summary>
internal static class MenuStyles
{
    /// <summary>菜单项行高：对齐 DataGrip 下拉项 24px 基线。</summary>
    internal const double ItemHeight = 24.0;

    /// <summary>菜单项左右内边距：标题左缘与快捷键右缘各留 8px。</summary>
    internal const double ItemHorizontalPadding = 8.0;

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
            _layoutStyleOwner = application;
        }
    }

    private static void Set(IResourceDictionary resources, string key, IBrush brush) => resources[key] = brush;
}
