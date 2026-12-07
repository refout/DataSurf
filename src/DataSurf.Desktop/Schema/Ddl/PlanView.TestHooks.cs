using Avalonia.Controls;

namespace DataSurf.Desktop.Schema.Ddl;

internal sealed partial class PlanView : UserControl
{
    /// <summary>代价图例是否可见（自检回读）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool LegendVisibleForTest => _legend.IsVisible;

}
