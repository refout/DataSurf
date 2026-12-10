using System.Diagnostics;
using DataSurf.Abstractions;
using DataSurf.Core.Audit;
using DataSurf.Core.Safety;
using DataSurf.Sql.Structure;

namespace DataSurf.Core;

/// <summary>单条语句的执行结果：语句原文、查询结果与总耗时。</summary>
/// <param name="Statement">实际执行的语句文本。</param>
/// <param name="Result">语句返回的查询结果与影响行数。</param>
/// <param name="Total">从发起到执行完成的总耗时。</param>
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

    /// <summary>
    /// 初始化执行管道，绑定环境标识、危险语句放行开关、审计存储与本次会话信息。
    /// </summary>
    /// <param name="environment">连接环境，为 production 时拒绝未显式放行的危险语句。</param>
    /// <param name="allowDangerous">是否显式放行无 where 的写语句与结构变更。</param>
    /// <param name="audit">审计存储；为空时写操作不留痕。</param>
    /// <param name="connectionName">审计与日志使用的连接名称。</param>
    /// <param name="sessionId">审计使用的会话标识。</param>
    /// <param name="viaAgent">本次是否经由 Agent 发起。</param>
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

    /// <summary>
    /// 预检后执行一条语句并计时、留痕；空语句与生产环境危险语句会被拒绝。
    /// </summary>
    /// <param name="session">已连接的数据库会话。</param>
    /// <param name="text">待执行语句文本。</param>
    /// <param name="cancellationToken">取消执行的令牌。</param>
    /// <returns>语句原文、查询结果与总耗时。</returns>
    /// <exception cref="ProviderException">语句为空、语法问题或被生产环境策略拒绝。</exception>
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
