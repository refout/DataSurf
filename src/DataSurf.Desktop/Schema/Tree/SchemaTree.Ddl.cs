using Avalonia.Controls;
using DataSurf.Abstractions;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema.Tree;

/// <summary>
/// DDL 预览、依赖关系、同库对象比较，以及例程重编译、物化视图刷新这组结构动作。
/// SQL 文本与目录查询在 Core 层按方言装配，这里只做界面编排与失败提示。
/// </summary>
internal sealed partial class SchemaTree
{
    /// <summary>打开对象 DDL 预览窗（复制/保存/在控制台打开复用同一窗口）。</summary>
    internal async Task ShowDdlPreviewAsync(ObjectRef reference, IDbSession session)
    {
        string? ddl;
        try
        {
            ddl = await SchemaDefinition.GetAsync(
                session,
                reference.Container,
                reference.Name,
                reference.Kind,
                CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            _report("读取 DDL 失败：" + ex.Message);
            return;
        }

        if (string.IsNullOrWhiteSpace(ddl))
        {
            _report(reference.Name + " 没有可读的定义");
            return;
        }

        if (TopLevel.GetTopLevel(_view) is not Window owner)
        {
            _report("没有可挂载的窗口");
            return;
        }

        var qualified = SchemaActions.QuoteQualified(session.Dialect, reference.Container, reference.Name);
        var window = DdlPreviewWindow.ForDdl(
            "DDL · " + reference.Name,
            qualified,
            ddl,
            text => _openDdlInConsole?.Invoke(text));
        window.Show(owner);
    }

    /// <summary>打开依赖关系弹窗：引用者与被引用对象都来自系统目录查询。</summary>
    internal async Task ShowDependenciesAsync(ObjectRef reference, IDbSession session)
    {
        IReadOnlyList<DependencyEntry> entries;
        try
        {
            entries = await SchemaDependencies.LoadAsync(
                session,
                reference.Container,
                reference.Name,
                reference.Kind,
                CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            _report("读取依赖失败：" + ex.Message);
            return;
        }

        var note = SchemaDependencies.SupportsCatalog(session.Dialect)
            ? "目录没有返回此对象的依赖记录。"
            : "当前数据库不提供对象依赖目录查询。";
        var owner = TopLevel.GetTopLevel(_view) as Window;
        DefinitionDependencyPopup.Show(owner, "依赖关系 · " + reference.Name, entries, note);
        _report("依赖关系：" + entries.Count + " 条");
    }

    /// <summary>同库同类型对象两两比较 DDL；不跨库，不与已保存连接比较。</summary>
    internal async Task CompareDdlWithOtherAsync(ObjectRef reference, IDbSession session)
    {
        var candidates = LoadedObjects()
            .Where(item => !item.Name.Equals(reference.Name, StringComparison.OrdinalIgnoreCase)
                           && item.Kind.Equals(reference.Kind, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (TopLevel.GetTopLevel(_view) is not Window owner)
        {
            _report("没有可挂载的窗口");
            return;
        }

        var fallback = candidates.FirstOrDefault()?.Name ?? string.Empty;
        var otherName = await DataSurf.Desktop.Shell.Windows.PromptWindow.ShowAsync(
            owner,
            "比较 DDL",
            "另一对象名（同一连接、同类型）",
            fallback,
            "比较",
            "只比较当前连接下同类型对象的定义，不跨库。");
        if (string.IsNullOrWhiteSpace(otherName))
        {
            return;
        }

        var other = candidates.FirstOrDefault(item =>
            item.Name.Equals(otherName, StringComparison.OrdinalIgnoreCase));
        var otherRef = other ?? new ObjectRef(reference.Container, otherName, reference.Kind);

        string? left;
        string? right;
        try
        {
            left = await SchemaDefinition.GetAsync(
                session, reference.Container, reference.Name, reference.Kind, CancellationToken.None);
            right = await SchemaDefinition.GetAsync(
                session, otherRef.Container, otherRef.Name, otherRef.Kind, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            _report("比较 DDL 失败：" + ex.Message);
            return;
        }

        var leftText = left ?? "（没有可读的定义）";
        var rightText = right ?? "（没有可读的定义）";
        var leftQualified = SchemaActions.QuoteQualified(session.Dialect, reference.Container, reference.Name);
        var rightQualified = SchemaActions.QuoteQualified(session.Dialect, otherRef.Container, otherRef.Name);
        var window = DdlPreviewWindow.ForDiff(
            leftQualified,
            leftText,
            rightQualified,
            rightText,
            text => _openDdlInConsole?.Invoke(text));
        window.Show(owner);
    }

    /// <summary>重编译例程：SQL Server 走 sp_recompile；PG/MySQL 目录不支持，如实提示。</summary>
    internal async Task RecompileRoutineAsync(ObjectRef reference, IDbSession session)
    {
        if (!session.Descriptor.Id.Equals("sqlserver", StringComparison.OrdinalIgnoreCase))
        {
            _report("当前数据库不支持重编译例程");
            return;
        }

        var qualified = SchemaActions.QuoteQualified(session.Dialect, reference.Container, reference.Name);
        try
        {
            await session.ExecuteAsync("exec sp_recompile " + qualified, CancellationToken.None);
            _report("已请求重编译 " + reference.Name);
        }
        catch (ProviderException ex)
        {
            _report("重编译失败：" + ex.Message);
        }
    }

    /// <summary>刷新物化视图：PG 走 REFRESH MATERIALIZED VIEW；其余方言不支持。</summary>
    internal async Task RefreshMatViewAsync(ObjectRef reference, IDbSession session)
    {
        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            _report("当前数据库不支持物化视图刷新");
            return;
        }

        var qualified = SchemaActions.QuoteQualified(session.Dialect, reference.Container, reference.Name);
        try
        {
            await session.ExecuteAsync("refresh materialized view " + qualified, CancellationToken.None);
            _report("已刷新物化视图 " + reference.Name);
        }
        catch (ProviderException ex)
        {
            _report("刷新失败：" + ex.Message);
        }
    }

    /// <summary>自检用：取对象 DDL 正文。</summary>
    internal Task<string?> DdlForTestAsync(ObjectRef reference, IDbSession session) =>
        SchemaDefinition.GetAsync(
            session,
            reference.Container,
            reference.Name,
            reference.Kind,
            CancellationToken.None);

    /// <summary>自检用：取对象依赖条目。</summary>
    internal Task<IReadOnlyList<DependencyEntry>> DependenciesForTestAsync(ObjectRef reference, IDbSession session) =>
        SchemaDependencies.LoadAsync(
            session,
            reference.Container,
            reference.Name,
            reference.Kind,
            CancellationToken.None);
}
