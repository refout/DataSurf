using System.Diagnostics;
using DataSurf.Abstractions;
using DataSurf.Core.Audit;
using DataSurf.Core.Safety;
using DataSurf.Sql.Structure;

namespace DataSurf.Core;

public sealed record ExecutionOutcome(string Statement, QueryResult Result, TimeSpan Total);

/// <summary>
/// 执行管道：预检、执行、计时、留痕。界面、CLI、MCP 三条入口共用这一条路径，
/// 因此“写操作要确认”“空语句拒绝”“写必须留痕”这类规则只在这里实现一次。
/// </summary>
public sealed class ExecutionPipeline
{
    private readonly string? _environment;
    private readonly bool _allowDangerous;
    private readonly AuditStore? _audit;
    private readonly string _connectionName;
    private readonly string _sessionId;
    private readonly bool _viaAgent;

    public ExecutionPipeline(
        string? environment = null,
        bool allowDangerous = false,
        AuditStore? audit = null,
        string connectionName = "",
        string sessionId = "",
        bool viaAgent = false)
    {
        _environment = environment;
        _allowDangerous = allowDangerous;
        _audit = audit;
        _connectionName = connectionName;
        _sessionId = sessionId;
        _viaAgent = viaAgent;
    }

    /// <summary>跑过多少条语句，会话摘要按它计数。</summary>
    public int StatementCount { get; private set; }

    /// <summary>生产连接默认拒绝无 where 的 update/delete 与结构变更，除非显式放行。</summary>
    private void Review(string sql)
    {
        var (risk, reason) = SqlRisk.Classify(sql);
        if (risk != StatementRisk.Destructive || _allowDangerous)
        {
            return;
        }

        if (string.Equals(_environment, "production", StringComparison.OrdinalIgnoreCase))
        {
            throw new ProviderException(
                ProviderErrorKind.Permission,
                "生产连接拒绝执行危险语句：" + reason + "。确认要执行请显式加 allowDangerous");
        }
    }

    public async Task<ExecutionOutcome> RunAsync(
        IDbSession session,
        string text,
        CancellationToken cancellationToken)
    {
        var trimmed = (text ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            throw new ProviderException(ProviderErrorKind.Syntax, "没有可执行的语句");
        }

        Review(trimmed);

        // 写操作先落 pending：审计写不进去就不执行，宁可失败也不留无痕改动
        AuditEntry? pending = null;
        if (_audit is not null && SqlRisk.IsWrite(trimmed))
        {
            pending = _audit.Begin("write", _connectionName, _sessionId, trimmed, _viaAgent);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var result = await session.ExecuteAsync(trimmed, cancellationToken);
            stopwatch.Stop();
            StatementCount++;

            if (pending is not null)
            {
                _audit!.Complete(
                    pending,
                    result.AffectedRows,
                    stopwatch.Elapsed.TotalMilliseconds,
                    "ok");
            }

            return new ExecutionOutcome(trimmed, result, stopwatch.Elapsed);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (pending is not null)
            {
                _audit!.Complete(
                    pending,
                    0,
                    stopwatch.Elapsed.TotalMilliseconds,
                    "error",
                    ex.Message);
            }

            throw;
        }
    }

    /// <summary>带参数执行：值走协议层绑定，语句本身不含字面量。</summary>
    public async Task<ExecutionOutcome> RunWithParametersAsync(
        IDbSession session,
        string text,
        ParameterPlan plan,
        CancellationToken cancellationToken)
    {
        var trimmed = (text ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            throw new ProviderException(ProviderErrorKind.Syntax, "没有可执行的语句");
        }

        Review(trimmed);

        AuditEntry? pending = null;
        if (_audit is not null && SqlRisk.IsWrite(trimmed))
        {
            pending = _audit.Begin("write", _connectionName, _sessionId, trimmed, _viaAgent);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var result = await session.ExecuteWithParametersAsync(
                plan.Sql,
                plan.Values,
                plan.Style == DataSurf.Sql.Structure.SqlParameterStyle.Named
                    ? DataSurf.Abstractions.SqlParameterStyle.Named
                    : DataSurf.Abstractions.SqlParameterStyle.Positional,
                cancellationToken);
            stopwatch.Stop();
            StatementCount++;

            if (pending is not null)
            {
                _audit!.Complete(pending, result.AffectedRows, stopwatch.Elapsed.TotalMilliseconds, "ok");
            }

            return new ExecutionOutcome(trimmed, result, stopwatch.Elapsed);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (pending is not null)
            {
                _audit!.Complete(pending, 0, stopwatch.Elapsed.TotalMilliseconds, "error", ex.Message);
            }

            throw;
        }
    }

    /// <summary>整段脚本逐条执行，返回每条的结果。分号、注释、字符串都由结构层判定。</summary>
    public async Task<IReadOnlyList<ExecutionOutcome>> RunScriptAsync(
        IDbSession session,
        string text,
        CancellationToken cancellationToken)
    {
        var statements = StatementSplitter.Split(text ?? string.Empty);
        var outcomes = new List<ExecutionOutcome>(statements.Count);
        foreach (var statement in statements)
        {
            var sql = statement.Slice(text!);
            if (string.IsNullOrWhiteSpace(sql))
            {
                continue;
            }

            outcomes.Add(await RunAsync(session, sql, cancellationToken));
        }

        if (outcomes.Count == 0)
        {
            throw new ProviderException(ProviderErrorKind.Syntax, "脚本里没有可执行的语句");
        }

        return outcomes;
    }

    /// <summary>执行光标所在的语句。切分交给结构层，管道只负责取区间。</summary>
    public async Task<ExecutionOutcome> RunAtCaretAsync(
        IDbSession session,
        string document,
        int caretOffset,
        CancellationToken cancellationToken)
    {
        var statements = StatementSplitter.Split(document);
        foreach (var statement in statements)
        {
            if (caretOffset >= statement.Start && caretOffset <= statement.End)
            {
                return await RunAsync(session, statement.Slice(document), cancellationToken);
            }
        }

        if (statements.Count == 0)
        {
            throw new ProviderException(ProviderErrorKind.Syntax, "光标处没有可执行的语句");
        }

        var last = statements[^1];
        return await RunAsync(session, last.Slice(document), cancellationToken);
    }
}
