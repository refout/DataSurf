using DataSurf.Core.Audit;

namespace DataSurf.Desktop.Workspace.Changeset;

/// <summary>变更阶段：待提交（内存态）/ 已提交（写库留痕）。</summary>
internal static class ChangeStage
{
    public const string Pending = "pending";
    public const string Submitted = "submitted";
}

/// <summary>一条变更记录：待提交的行级修改，或已落库的写操作留痕。</summary>
internal sealed record ChangeRecord(
    string Id,
    string Stage,
    string Schema,
    string Table,
    string Summary,
    string SqlPreview,
    long Affected,
    string Status,
    DateTimeOffset At)
{
    /// <summary>待提交修改的展示标题。</summary>
    public string Display => string.IsNullOrWhiteSpace(Table)
        ? Summary
        : (string.IsNullOrWhiteSpace(Schema) ? Table : Schema + "." + Table) + " · " + Summary;
}

/// <summary>
/// 变更集聚合模型：待提交改动来自结果网格的内存编辑，已提交部分来自只追加的审计留痕。
/// 模型不直接碰网格或会话，数据由外壳回调喂入；提交 / 撤销动作也走回调。
/// </summary>
internal sealed class ChangesetModel
{
    private readonly List<ChangeRecord> _pending = new();
    private readonly List<ChangeRecord> _submitted = new();

    /// <summary>当前待提交的变更，按加入顺序排列。</summary>
    public IReadOnlyList<ChangeRecord> Pending => _pending;

    /// <summary>已提交（写库留痕）的变更，时间倒序。</summary>
    public IReadOnlyList<ChangeRecord> Submitted => _submitted;

    /// <summary>替换待提交集合。</summary>
    public void LoadPending(IEnumerable<ChangeRecord> pending)
    {
        _pending.Clear();
        _pending.AddRange(pending);
    }

    /// <summary>从审计库读取已提交写操作留痕；审计只追加，这里只读不删。</summary>
    public void LoadSubmitted(AuditStore store)
    {
        _submitted.Clear();
        foreach (var entry in store.Read("write", 500))
        {
            _submitted.Add(new ChangeRecord(
                entry.Id,
                ChangeStage.Submitted,
                string.Empty,
                string.Empty,
                entry.Statement.ReplaceLineEndings(" "),
                entry.Statement,
                entry.Affected,
                entry.Status,
                entry.At));
        }
    }

    /// <summary>提交成功后清空待提交集合；已提交部分由审计留痕在下次刷新时并入。</summary>
    public void ClearPending() => _pending.Clear();

    /// <summary>撤销一条待提交改动；已提交的不在模型内撤销，交回库侧处理。</summary>
    public bool RemovePending(string id) => _pending.RemoveAll(item => item.Id == id) > 0;
}
