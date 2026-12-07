using Avalonia.Controls;

namespace DataSurf.Desktop.Connections.Profiles;

internal sealed partial class LinkedDataSourcePanel : Window
{
    /// <summary>自检回读：是否判定两表同构。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    public bool SameStructureForTest => _sameStructure;

    /// <summary>自检回读：当前 DDL 预览文本。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    public string DdlPreviewForTest => _ddlPreviewText;

    /// <summary>自检装载：选定源/目标连接与表后重建映射与 DDL。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    public async Task LoadForTestAsync(string sourceConnection, string sourceTable, string targetConnection, string targetTable)
    {
        await SelectAsync(_sourceConn, sourceConnection);
        await OnSourceConnectionChangedAsync();
        await SelectAsync(_sourceTable, sourceTable);
        await SelectAsync(_targetConn, targetConnection);
        await OnTargetConnectionChangedAsync();
        await SelectAsync(_targetTable, targetTable);
        await RebuildMappingAsync();
    }

    /// <summary>自检钩子：保存当前映射到持久化存储。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Task PersistMappingForTestAsync() => SaveMappingAsync();

    /// <summary>自检钩子：列出某连接下的表名。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task<string[]> TableNamesForTestAsync(string connectionName) =>
        (await TableNamesAsync(connectionName)).ToArray();

}
