using Avalonia.Controls;
using DataSurf.Abstractions;
using DataSurf.Core.Results;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema.Tree;
/// <summary>
/// 菜单回调派发出的对象动作：内容比较、建表脚本、家族引用、模型统计与 DDL 入控制台。
/// </summary>
internal sealed partial class SchemaTree
{

    /// <summary>装配对象 DDL：优先服务器原文，取不到时按列结构重建 CREATE TABLE。</summary>
    internal async Task<string?> ComposeObjectDdlAsync(ObjectRef reference, IDbSession session)
    {
        string? definition = null;
        try
        {
            definition = await session.GetObjectDefinitionAsync(reference.Container, reference.Name, CancellationToken.None);
        }
        catch (ProviderException)
        {
            definition = null;
        }

        if (!string.IsNullOrWhiteSpace(definition))
        {
            return definition;
        }

        try
        {
            var columns = await session.GetColumnsAsync(reference.Container, reference.Name, CancellationToken.None);
            return columns.Count == 0
                ? null
                : TableDdlGenerator.CreateTable(reference.Container, reference.Name, columns, session.Dialect);
        }
        catch (ProviderException)
        {
            return null;
        }
    }

    private async Task OpenDdlInConsoleAsync(ObjectRef reference, IDbSession session)
    {
        var ddl = await ComposeObjectDdlAsync(reference, session);
        if (string.IsNullOrWhiteSpace(ddl))
        {
            _report(reference.Name + " 没有可读的定义");
            return;
        }

        if (_openDdlInConsole is null)
        {
            _report("当前外壳未接入控制台打开入口");
            return;
        }

        _openDdlInConsole(ddl);
        _report("定义已放入新标签页");
    }

    /// <summary>用法命中跳转：表 / 视图走数据页打开通道，其余对象走 DDL 入控制台通道。</summary>
    private void JumpFromUsageHit(IDbSession session, UsageHit hit)
    {
        var isTabular = hit.ObjectKind.Equals("table", StringComparison.OrdinalIgnoreCase)
            || hit.ObjectKind.Equals("view", StringComparison.OrdinalIgnoreCase);
        if (isTabular)
        {
            _openTable(hit.ObjectSchema, hit.ObjectName);
            return;
        }

        _ = OpenUsageDefinitionInConsoleAsync(session, hit);
    }

    private async Task OpenUsageDefinitionInConsoleAsync(IDbSession session, UsageHit hit)
    {
        string? definition;
        try
        {
            definition = await session.GetObjectDefinitionAsync(hit.ObjectSchema, hit.ObjectName, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            _report("打开定义失败：" + ex.Message);
            return;
        }

        if (string.IsNullOrWhiteSpace(definition))
        {
            _report(hit.ObjectName + " 没有可读的定义");
            return;
        }

        if (_openDdlInConsole is null)
        {
            _report("当前外壳未接入控制台打开入口");
            return;
        }

        _openDdlInConsole(definition);
    }

    private async Task CompareWithOtherTableAsync(ObjectRef reference, IDbSession session)
    {
        if (TopLevel.GetTopLevel(_view) is not Window owner)
        {
            _report("没有可挂载的窗口");
            return;
        }

        var other = await PromptWindow.ShowAsync(
            owner,
            "比较内容",
            "另一张表（同一 schema 下的表名）",
            reference.Name,
            "比较",
            "各取前 500 行做行级比较；列结构不同时按列名交集比较。");
        if (string.IsNullOrWhiteSpace(other))
        {
            return;
        }

        var dialect = session.Dialect;
        var leftSql = dialect.Page(
            "select * from " + SchemaActions.QuoteQualified(dialect, reference.Container, reference.Name),
            500, 0);
        var rightSql = dialect.Page(
            "select * from " + SchemaActions.QuoteQualified(dialect, reference.Container, other),
            500, 0);

        QueryResult left;
        QueryResult right;
        try
        {
            left = await session.ExecuteAsync(leftSql, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            _report("读取 " + reference.Name + " 失败：" + ex.Message);
            return;
        }

        try
        {
            right = await session.ExecuteAsync(rightSql, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            _report("读取 " + other + " 失败：" + ex.Message);
            return;
        }

        var diff = ResultSetDiff.Compare(left, right);
        var window = new ResultCompareWindow(diff, reference.Name, other);
        window.Show(owner);
        _report("比较 " + reference.Name + " 与 " + other + "：" + diff.Rows.Count + " 处差异");
    }

    private async Task CopyTableAsync(ObjectRef reference, IDbSession session, bool withData)
    {
        if (TopLevel.GetTopLevel(_view) is not Window owner)
        {
            _report("没有可挂载的窗口");
            return;
        }

        var target = await PromptWindow.ShowAsync(
            owner,
            "复制表",
            "新表名",
            reference.Name + "_copy",
            "生成脚本",
            "只生成 CTAS 脚本到编辑器，不直接建表；空表只搬结构，含数据连行一起复制。");
        if (string.IsNullOrWhiteSpace(target))
        {
            return;
        }

        var statement = SchemaActions.CopyTableAs(session.Dialect, reference.Container, reference.Name, target, withData);
        _insertText?.Invoke(statement);
        _report("已生成 " + reference.Name + " → " + target + " 的建表脚本");
    }

    /// <summary>相关对象（家族）：列出引用当前表/视图的视图与外键，弹窗只读展示。</summary>
    private async Task ShowFamilyAsync(ObjectRef reference, IDbSession session)
    {
        IReadOnlyList<(string Kind, string Name)> family;
        try
        {
            family = await SchemaRestFamily.LoadAsync(
                session, reference.Container, reference.Name, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            _report("读取相关对象失败：" + ex.Message);
            return;
        }

        var detail = family.Count == 0
            ? "没有引用此对象的视图或外键。"
            : string.Join("\n", family.Select(item => item.Kind + "  " + item.Name));
        var owner = TopLevel.GetTopLevel(_view) as Window;
        var window = new InfoWindow(
            "相关对象 · " + reference.Name,
            reference.Container + "." + reference.Name + " 的引用",
            detail);
        if (owner is null)
        {
            window.Show();
        }
        else
        {
            window.Show(owner);
        }

        _report("相关对象：" + family.Count + " 处引用");
    }

    /// <summary>模型统计：先数树里已加载的本容器对象；没加载过才补查这一个容器，不扫全库。</summary>
    private async Task ShowModelStatistics(ContainerInfo container, IDbSession session)
    {
        var loaded = LoadedObjects()
            .Where(o => o.Container.Equals(container.Name, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        IEnumerable<string> kinds = loaded.Select(static o => o.Kind);
        if (loaded.Length == 0)
        {
            IReadOnlyList<DbObject> fetched;
            try
            {
                fetched = await session.GetObjectsAsync(container.Name, CancellationToken.None);
            }
            catch (ProviderException ex)
            {
                _report("读取 " + container.Name + " 失败：" + ex.Message);
                return;
            }

            kinds = fetched.Select(static o => o.Kind);
        }

        var counts = SchemaActions.CountByKind(kinds);
        var total = counts.Values.Sum();
        var lines = new List<string> { "模式 " + container.Name + " · " + total + " 个对象" };
        foreach (var (kind, count) in counts)
        {
            lines.Add(GroupLabel(kind) + "  " + count);
        }

        var owner = TopLevel.GetTopLevel(_view) as Window;
        var window = new InfoWindow("模型统计", container.Name, string.Join("\n", lines));
        if (owner is null)
        {
            window.Show();
        }
        else
        {
            window.Show(owner);
        }

        _report("模型统计：" + total + " 个对象");
    }
}
