using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema.Ddl;

internal sealed partial class SchemaImportWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static SchemaImportWindow ForTest(IDbSession? session, Action onImported) =>
        new(session, onImported);

    /// <summary>预览到的待执行语句条数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int PlanCountForTest => _current.Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal string LastStatusForTest => _status.Text ?? string.Empty;

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool IsClosedForTest => _closed;

    /// <summary>自检写入脚本并刷新预览。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetScriptForTest(string script)
    {
        _script.Text = script;
        RebuildPlan();
    }

    /// <summary>自检直接跑执行流程，返回状态行摘要。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task<string> ExecuteForTestAsync()
    {
        await ExecuteAsync();
        return _status.Text ?? string.Empty;
    }

}
