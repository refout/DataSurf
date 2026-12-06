namespace DataSurf.Abstractions;

/// <summary>
/// 跨层共享的取数上限。Provider 读取侧不直接依赖界面设置，
/// 启动时由桌面层把 <see cref="DataSurf.Core.Settings.UiSettings"/> 里的行上限同步进来；
/// 未同步时回落到默认值。
/// </summary>
public static class ProviderLimits
{
    /// <summary>单次读取行数下限保护，避免配置写成 0 或负数。</summary>
    public const int MinResultRowLimit = 50;

    /// <summary>单次读取行数硬上限：100 万行，超出即截断并在结果里标注。</summary>
    public const int MaxResultRowLimit = 1_000_000;

    /// <summary>单次读取的行数上限；默认 20000。</summary>
    public static int ResultRowLimit { get; set; } = 20_000;

    /// <summary>把外部传入的行上限夹到 [Min, Max] 区间。</summary>
    public static int ClampResultRowLimit(int value) =>
        Math.Clamp(value, MinResultRowLimit, MaxResultRowLimit);
}
