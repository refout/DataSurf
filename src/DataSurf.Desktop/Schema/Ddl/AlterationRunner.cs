using DataSurf.Abstractions;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema.Ddl;

/// <summary>一次变更执行的回读结果：是否成功、明细、变更后的约束与注释快照。</summary>
internal sealed record AlterRunOutcome(
    bool Succeeded,
    string Detail,
    IReadOnlyList<ConstraintRow> ConstraintsAfter,
    string? CommentAfter);

/// <summary>
/// 对象变更的编排：拼 DDL → 确认后执行 → 回读目录验证。弹窗面板与无人值守自检
/// 共用这一套；UI 只负责预览和确认，不在这里拼语句。
/// </summary>
internal static class AlterationRunner
{
    /// <summary>写回表注释；返回变更后的注释与约束快照。</summary>
    public static async Task<AlterRunOutcome> ApplyCommentAsync(
        IDbSession session,
        ObjectRef reference,
        string comment,
        CancellationToken cancellationToken)
    {
        var statements = AlterationService.CommentOnTable(session.Dialect, reference.Container, reference.Name, comment);
        if (statements.Count == 0)
        {
            return new AlterRunOutcome(false, "当前数据源不支持表注释写回", Array.Empty<ConstraintRow>(), null);
        }

        await ExecuteAsync(session, statements, cancellationToken);
        var afterComment = await AlterationService.ReadTableCommentAsync(session, reference.Container, reference.Name, cancellationToken);
        var constraints = await SafeReadConstraintsAsync(session, reference, cancellationToken);
        var ok = string.Equals(afterComment?.Trim() ?? string.Empty, comment.Trim(), StringComparison.Ordinal);
        return new AlterRunOutcome(ok, "注释已写回：" + (afterComment ?? string.Empty), constraints, afterComment);
    }

    /// <summary>添加一条约束（CHECK / 唯一 / 主键 / 外键）。</summary>
    public static async Task<AlterRunOutcome> AddConstraintAsync(
        IDbSession session,
        ObjectRef reference,
        AlterConstraintKind kind,
        string constraintName,
        IReadOnlyList<string> columns,
        string? expression,
        string? refQualified,
        IReadOnlyList<string>? refColumns,
        CancellationToken cancellationToken)
    {
        var statements = AlterationService.AddConstraint(
            session.Dialect,
            reference.Container,
            reference.Name,
            kind,
            constraintName,
            columns,
            expression,
            refQualified,
            refColumns);
        if (statements.Count == 0)
        {
            return new AlterRunOutcome(false, "约束类型无法在当前数据源上生成 DDL", Array.Empty<ConstraintRow>(), null);
        }

        await ExecuteAsync(session, statements, cancellationToken);
        var constraints = await SafeReadConstraintsAsync(session, reference, cancellationToken);
        var ok = constraints.Any(row => row.Name.Equals(constraintName, StringComparison.OrdinalIgnoreCase));
        return new AlterRunOutcome(ok, ok ? "约束已生效：" + constraintName : "回读未找到新约束", constraints, null);
    }

    /// <summary>摘除一条约束（外键 / 主键 / 唯一 / CHECK）。</summary>
    public static async Task<AlterRunOutcome> DropConstraintAsync(
        IDbSession session,
        ObjectRef reference,
        string constraintName,
        AlterConstraintKind? kind,
        CancellationToken cancellationToken)
    {
        var statement = AlterationService.DropConstraint(session.Dialect, reference.Container, reference.Name, constraintName, kind);
        await ExecuteAsync(session, new[] { statement }, cancellationToken);
        var constraints = await SafeReadConstraintsAsync(session, reference, cancellationToken);
        var ok = constraints.All(row => !row.Name.Equals(constraintName, StringComparison.OrdinalIgnoreCase));
        return new AlterRunOutcome(ok, ok ? "约束已摘除：" + constraintName : "回读仍存在该约束", constraints, null);
    }

    private static async Task ExecuteAsync(IDbSession session, IReadOnlyList<string> statements, CancellationToken cancellationToken)
    {
        var began = false;
        try
        {
            await session.BeginAsync(cancellationToken);
            began = true;
        }
        catch (ProviderException)
        {
            // 不支持显式事务的 provider 按顺序逐条执行。
        }

        try
        {
            foreach (var statement in statements)
            {
                await session.ExecuteAsync(statement, cancellationToken);
            }

            if (began)
            {
                await session.CommitAsync(cancellationToken);
            }
        }
        catch
        {
            if (began)
            {
                try
                {
                    await session.RollbackAsync(cancellationToken);
                }
                catch (Exception)
                {
                    // 回滚失败不掩盖原始错误。
                }
            }

            throw;
        }
    }

    private static async Task<IReadOnlyList<ConstraintRow>> SafeReadConstraintsAsync(
        IDbSession session,
        ObjectRef reference,
        CancellationToken cancellationToken)
    {
        try
        {
            return await AlterationService.ReadConstraintsAsync(session, reference.Container, reference.Name, cancellationToken);
        }
        catch (ProviderException)
        {
            return Array.Empty<ConstraintRow>();
        }
    }
}
