namespace DataSurf.Core.Settings;

/// <summary>
/// IDE 缩放纯口径：百分比 ↔ 系数换算，不依赖任何界面控件。
/// 实拍依据 capture-report-20261208.md §8：100/150/200 三档等比重排版，
/// 行高、字号、列宽、图标统一乘系数；禁止整棵视觉树做位图拉伸。
/// </summary>
public static class UiScale
{
    /// <summary>默认缩放百分比（100%）。</summary>
    public const int DefaultPercent = 100;

    /// <summary>下限百分比。</summary>
    public const int MinPercent = 100;

    /// <summary>上限百分比。</summary>
    public const int MaxPercent = 200;

    /// <summary>档位步进（百分点）。</summary>
    public const int StepPercent = 50;

    /// <summary>实拍确认的三档：100 / 150 / 200。</summary>
    public static readonly int[] Levels = [MinPercent, MinPercent + StepPercent, MaxPercent];

    /// <summary>把任意百分比夹到 100–200 区间；越界按最近边界落。</summary>
    public static int Clamp(int percent) => Math.Clamp(percent, MinPercent, MaxPercent);

    /// <summary>百分比 → 缩放系数：100→1.0、150→1.5、200→2.0。</summary>
    public static double Factor(int percent) => Clamp(percent) / 100.0;

    /// <summary>基值 × 当前系数；行高、字号、列宽等基值先乘系数再重新排版，不靠位图放大。</summary>
    public static double Apply(double baseValue, int percent) => baseValue * Factor(percent);

    /// <summary>上调一档：100→150→200，已在顶档保持 200。</summary>
    public static int Increase(int percent) => Step(percent, +1);

    /// <summary>下调一档：200→150→100，已在底档保持 100。</summary>
    public static int Decrease(int percent) => Step(percent, -1);

    private static int Step(int percent, int direction)
    {
        var clamped = Clamp(percent);
        var index = Levels.IndexOf(clamped);
        if (index < 0)
        {
            index = NearestLevelIndex(clamped);
        }

        var next = Math.Clamp(index + direction, 0, Levels.Length - 1);
        return Levels[next];
    }

    private static int NearestLevelIndex(int percent)
    {
        var best = 0;
        var bestDistance = int.MaxValue;
        for (var i = 0; i < Levels.Length; i++)
        {
            var distance = Math.Abs(Levels[i] - percent);
            if (distance < bestDistance)
            {
                best = i;
                bestDistance = distance;
            }
        }

        return best;
    }
}
