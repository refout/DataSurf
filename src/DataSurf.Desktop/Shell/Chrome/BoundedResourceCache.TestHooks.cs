namespace DataSurf.Desktop.Shell.Chrome;

internal sealed partial class BoundedResourceCache<TKey, TValue> where TKey : notnull
{
    /// <summary>自检回读：当前项数、容量、命中、未命中、淘汰。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    public (int Count, int Capacity, long Hits, long Misses, long Evictions) StatsForTest() =>
        (Count, _capacity, Hits, Misses, Evictions);

}
