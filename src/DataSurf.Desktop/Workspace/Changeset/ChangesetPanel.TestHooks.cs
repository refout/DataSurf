using Avalonia.Controls;

namespace DataSurf.Desktop.Workspace.Changeset;

internal sealed partial class ChangesetPanel : Window
{
    /// <summary>面板当前待提交条数，自检回读用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int PendingCountForTest => _model.Pending.Count;

    /// <summary>面板当前已提交留痕条数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int SubmittedCountForTest => _model.Submitted.Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal Task<(bool Ok, string Message)> SubmitForTestAsync() => SubmitAllAsync();

    // 仅供测试/自检使用：产品代码不得调用。
    internal (bool Ok, string Message) RevertSelectedForTest() => RevertSelected();

}
