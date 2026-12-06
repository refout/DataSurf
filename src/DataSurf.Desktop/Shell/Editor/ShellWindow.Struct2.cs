using DataSurf.Abstractions;
using DataSurf.Core.Actions;
using DataSurf.Core.Schema;
using DataSurf.Core.Sql;
using SchemaObjectRef = DataSurf.Desktop.Schema.Tree.ObjectRef;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// B5 结构编辑器与 DDL 长尾的桌面层出口：把 Core 侧的纯变换接到编辑器、控制台与结构树。
/// 动作入口在菜单/工具栏装配，本分部只暴露自检与复用所需的内部钩子，不另起假会话。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>自检把临时会话绑到外壳，供数据编辑器页签走真实会话加载行。</summary>
    internal void Struct2BindSession(IDbSession session) => _session = session;

    /// <summary>item 11：把对象 DDL 放进新查询页签（复用既有 DDL 页链路）。</summary>
    internal string Struct2OpenDdlInTab(string ddl)
    {
        OpenDdlInTab(ddl);
        return ddl;
    }

    /// <summary>item 9：按当前对象与方言出 SELECT/INSERT/UPDATE/DELETE 四类模板。</summary>
    internal async Task<IReadOnlyDictionary<string, string>> Struct2TemplatesAsync(SchemaObjectRef reference)
    {
        var session = _session ?? throw new ProviderException(ProviderErrorKind.Unknown, "尚未连接");
        var columns = await session.GetColumnsAsync(reference.Container, reference.Name, CancellationToken.None);
        return SqlScriptTemplates.All(session.Dialect, reference.Container, reference.Name, columns);
    }

    /// <summary>item 5：解析语句里的 FROM/JOIN 表引用，供定位到结构树。</summary>
    internal static IReadOnlyList<TableReference> Struct2ExtractReferences(string sql) =>
        TableReferenceExtractor.Extract(sql);

    /// <summary>item 14：给 FROM/JOIN 表引入别名并替换引用。</summary>
    internal static AliasPlan Struct2IntroduceAlias(string sql) => AliasIntroducer.Introduce(sql);

    /// <summary>item 12：把选中片段抽成三方言函数/过程原文。</summary>
    internal static IReadOnlyList<ExtractedRoutine> Struct2ExtractRoutines(string fragment, string? routineName) =>
        FunctionExtract.ExtractAll(fragment, routineName);

    /// <summary>item 4：构造参数编辑模型，识别 $1 / ? / @p0 三类占位符。</summary>
    internal static ParameterEditModel Struct2ParameterModel(string sql) => new(sql);

    /// <summary>item 13：保存一条命名查询并回读列表，验证落库后可见。</summary>
    internal static (int Saved, IReadOnlyList<NamedQuery> List) Struct2SaveNamedQuery(
        string name, string sql, string? provider)
    {
        var store = NamedQueryStore.Default;
        store.Save(new NamedQuery(string.Empty, name, null, sql, provider));
        return (1, store.List());
    }

    /// <summary>item 3：按切换后的方言跑一条特有探测语句并回读首行。</summary>
    internal async Task<string> Struct2DialectProbeAsync(string dialectId)
    {
        var session = _session ?? throw new ProviderException(ProviderErrorKind.Unknown, "尚未连接");
        var result = await session.ExecuteAsync(DialectSwitch.ProbeStatement(dialectId), CancellationToken.None);
        return result.Rows.Count > 0 ? Convert.ToString(result.Rows[0][0]) ?? string.Empty : string.Empty;
    }
}
