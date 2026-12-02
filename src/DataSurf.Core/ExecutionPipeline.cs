using System.Diagnostics;
using DataSurf.Abstractions;
using DataSurf.Sql.Structure;

namespace DataSurf.Core;

public sealed record ExecutionOutcome(string Statement, QueryResult Result, TimeSpan Total);

/// <summary>
/// 执行管道：预检、执行、计时。界面、CLI、MCP 三条入口共用这一条路径，
/// 因此“写操作要确认”“空语句拒绝”这类规则只在这里实现一次。
/// </summary>
public sealed class ExecutionPipeline
{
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

        var stopwatch = Stopwatch.StartNew();
        var result = await session.ExecuteAsync(trimmed, cancellationToken);
        stopwatch.Stop();
        return new ExecutionOutcome(trimmed, result, stopwatch.Elapsed);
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
