namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 固定容量 LRU 资源缓存：超出容量淘汰最久未使用的项；命中 / 未命中 / 淘汰计数供自检回读。
/// 用于图标元数据等可重复解析的轻量资源，缓存项数量有上限、不会无限追加。
/// 控件实例受 Avalonia 视觉树归属约束（一个控件不能挂两个父级），不进本缓存。
/// </summary>
/// <typeparam name="TKey">缓存键，须可空安全且可比较。</typeparam>
/// <typeparam name="TValue">缓存值。</typeparam>
internal sealed class BoundedResourceCache<TKey, TValue> where TKey : notnull
{
    private readonly int _capacity;
    private readonly Dictionary<TKey, LinkedListNode<(TKey Key, TValue Value)>> _map;
    private readonly LinkedList<(TKey Key, TValue Value)> _lru = new();

    /// <summary>缓存命中次数。</summary>
    public long Hits { get; private set; }

    /// <summary>缓存未命中次数。</summary>
    public long Misses { get; private set; }

    /// <summary>因容量上限被淘汰的次数。</summary>
    public long Evictions { get; private set; }

    /// <summary>当前缓存项数。</summary>
    public int Count => _map.Count;

    /// <summary>容量上限。</summary>
    public int Capacity => _capacity;

    public BoundedResourceCache(int capacity)
    {
        _capacity = Math.Max(1, capacity);
        _map = new Dictionary<TKey, LinkedListNode<(TKey Key, TValue Value)>>();
    }

    /// <summary>命中则刷新 LRU 顺序并返回缓存值；未命中用工厂构造后入缓存，超容量淘汰队尾。</summary>
    public TValue GetOrAdd(TKey key, Func<TKey, TValue> factory)
    {
        if (_map.TryGetValue(key, out var node))
        {
            _lru.Remove(node);
            _lru.AddFirst(node);
            Hits++;
            return node.Value.Value;
        }

        Misses++;
        var value = factory(key);
        var newNode = new LinkedListNode<(TKey Key, TValue Value)>((key, value));
        _map[key] = newNode;
        _lru.AddFirst(newNode);

        if (_lru.Count > _capacity)
        {
            var tail = _lru.Last!;
            _lru.Remove(tail);
            _map.Remove(tail.Value.Key);
            Evictions++;
        }

        return value;
    }

    /// <summary>自检回读：当前项数、容量、命中、未命中、淘汰。</summary>
    public (int Count, int Capacity, long Hits, long Misses, long Evictions) StatsForTest() =>
        (Count, _capacity, Hits, Misses, Evictions);
}
