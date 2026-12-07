using Avalonia.Controls;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Shell.Windows;

internal sealed partial class ProblemsListView : Window
{
    /// <summary>自检回读：当前列表条数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int CountForTest => _diagnostics.Count;

    /// <summary>自检回读：当前选中的诊断。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal SqlDiagnostic? SelectedForTest => SelectedDiagnostic();

    /// <summary>自检：选中第一条并触发跳转。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void JumpFirstForTest()
    {
        if (_diagnostics.Count == 0)
        {
            return;
        }

        _list.SelectedIndex = 0;
        JumpSelected();
    }

}
