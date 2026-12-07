using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema.Windows;

internal sealed partial class SchemaFullTextWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static SchemaFullTextWindow ForTest(IDbSession? session, Action<ObjectRef> openTable, Func<ObjectRef, Task> openDefinition) =>
        new(session, openTable, openDefinition);

    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<DefinitionSearchHit> LastHitsForTest => _hits;

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool IsClosedForTest => _closed;

    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task RunForTestAsync(string keyword)
    {
        _query.Text = keyword;
        await SearchAsync();
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal DefinitionSearchHit? LastActivatedForTest { get; private set; }

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateFirstForTest()
    {
        if (_hits.Count > 0)
        {
            Activate(_hits[0]);
        }
    }

}
