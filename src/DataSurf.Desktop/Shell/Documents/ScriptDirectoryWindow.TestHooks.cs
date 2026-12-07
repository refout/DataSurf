using Avalonia.Controls;

namespace DataSurf.Desktop.Shell.Documents;

internal sealed partial class ScriptDirectoryWindow : Window
{
    /// <summary>自检回读：分组数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    public int GroupCountForTest => _groups.Count;

    /// <summary>自检回读：动作总数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    public int ActionCountForTest => _groups.Sum(static group => group.Actions.Count);

    /// <summary>自检回读：各组标题与条数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    public string SummaryForTest => string.Join(
        " | ",
        _groups.Select(static group => group.Title + "=" + group.Actions.Count));

}
