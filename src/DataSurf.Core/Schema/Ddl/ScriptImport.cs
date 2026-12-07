using DataSurf.Abstractions;
using DataSurf.Sql.Structure;

namespace DataSurf.Core.Schema.Ddl;

/// <summary>导入脚本里的一条待执行语句；预览窗按它逐条列出。</summary>
public sealed record ImportStatement(int Index, string Text);

/// <summary>导入计划：切分后的语句清单，执行前先预览，不在切分阶段碰数据库。</summary>
public sealed record ImportPlan(IReadOnlyList<ImportStatement> Statements)
{
    /// <summary>待执行语句条数。</summary>
    public int Count => Statements.Count;
}

/// <summary>导入执行结果：已执行条数、成功条数与逐条错误说明。</summary>
public sealed record ImportOutcome(int Executed, int Succeeded, IReadOnlyList<string> Errors)
{
    /// <summary>是否全部语句执行成功。</summary>
    public bool AllSucceeded => Errors.Count == 0 && Executed > 0;
}

/// <summary>
/// 结构导入向导的模型层：把 DDL 脚本切成语句清单供预览，确认后逐条在会话上执行；
/// 单条失败不中断后续语句，错误汇总到结果里回读。
/// </summary>
public static class ScriptImport
{
    /// <summary>按语句边界切分脚本；注释、引号与美元引用里的分号不算分隔符。</summary>
    public static ImportPlan Plan(string script)
    {
        var ranges = StatementSplitter.Split(script ?? string.Empty);
        var statements = new List<ImportStatement>(ranges.Count);
        var index = 1;
        foreach (var range in ranges)
        {
            var text = range.Slice(script!).Trim();
            if (text.Length == 0)
            {
                continue;
            }

            statements.Add(new ImportStatement(index++, text));
        }

        return new ImportPlan(statements);
    }

    /// <summary>逐条执行计划里的语句；失败条目记入错误清单，继续跑后面的语句。</summary>
    public static async Task<ImportOutcome> ExecuteAsync(
        IDbSession session,
        ImportPlan plan,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        var succeeded = 0;
        foreach (var statement in plan.Statements)
        {
            try
            {
                await session.ExecuteAsync(statement.Text, cancellationToken);
                succeeded++;
            }
            catch (ProviderException ex)
            {
                errors.Add("#" + statement.Index + " " + ex.Message);
            }
        }

        return new ImportOutcome(plan.Count, succeeded, errors);
    }
}
