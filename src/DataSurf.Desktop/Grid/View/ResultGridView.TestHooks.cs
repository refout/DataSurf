namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    /// <summary>自检回读：第四批动作事件是否已被外壳订阅（表数据页接线用）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool Grid4WiredForTest =>
        DumpRequested is not null
        && AddColumnRequested is not null
        && ImportCsvRequested is not null
        && ColumnOptionsRequested is not null;

}
