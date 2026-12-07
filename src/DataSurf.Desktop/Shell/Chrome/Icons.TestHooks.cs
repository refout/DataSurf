namespace DataSurf.Desktop.Shell.Chrome;

internal static partial class Icons
{
    /// <summary>自检回读图标缓存命中 / 淘汰统计。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal static (int Count, int Capacity, long Hits, long Misses, long Evictions) IconCacheStatsForTest() =>
        IconCache.StatsForTest();

}
