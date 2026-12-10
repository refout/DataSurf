using Avalonia;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 间距刻度体系（4/8/12/16/24）的资源出口：把 <see cref="Tokens"/> 的五档语义间距注入应用资源字典，
/// XAML 以 DynamicResource 消费；C# 用点直接引用
/// <see cref="Tokens.IconTextGap"/> / <see cref="Tokens.GroupGap"/> / <see cref="Tokens.PanelInset"/> /
/// <see cref="Tokens.SectionGap"/> / <see cref="Tokens.BlockGap"/>。
/// 层级口径：图标-文字 4、组内元素 8、面板内边距 12、区块之间 16、大区块 24。
/// 本分部只注册间距资源，不改既有控件色值与已定按钮 / 页签 / 分割条规格。
/// </summary>
internal static class SpacingStyles
{
    /// <summary>间距资源键：图标与相邻文字之间（4px）。</summary>
    public const string IconTextGapKey = "DSSpace4";

    /// <summary>间距资源键：同一组内相邻控件之间（8px）。</summary>
    public const string GroupGapKey = "DSSpace8";

    /// <summary>间距资源键：面板 / 浮层四边内边距（12px）。</summary>
    public const string PanelInkeySetKey = "DSSpace12";

    /// <summary>间距资源键：相邻功能区块之间（16px）。</summary>
    public const string SectionGapKey = "DSSpace16";

    /// <summary>间距资源键：页面级大区块之间（24px）。</summary>
    public const string BlockGapKey = "DSSpace24";

    /// <summary>已挂载间距资源的应用实例；换实例时再挂一次，避免同一实例重复叠加。</summary>
    private static Application? _owner;

    /// <summary>
    /// 把五档间距刻度注册进应用资源字典。产品在 XAML 加载之后调用一次；
    /// 无头测试在挂载主题之后调用同一注册器，保证两套环境读到同一套刻度。
    /// </summary>
    /// <param name="application">当前应用实例。</param>
    public static void Register(Application application)
    {
        if (ReferenceEquals(_owner, application))
        {
            return;
        }

        var resources = application.Resources;
        resources[IconTextGapKey] = Tokens.IconTextGap;
        resources[GroupGapKey] = Tokens.GroupGap;
        resources[PanelInkeySetKey] = Tokens.PanelInset;
        resources[SectionGapKey] = Tokens.SectionGap;
        resources[BlockGapKey] = Tokens.BlockGap;

        _owner = application;
    }
}
