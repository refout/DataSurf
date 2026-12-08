using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// IDE 缩放：网格行高、表头、字形/排序标记字号、列宽估算与结构树行高按系数重排版；
/// 不做整棵视觉树的位图拉伸。
/// </summary>
internal sealed partial class ShellWindow
{
    private void ZoomIdeIn() => ChangeIdeZoom(UiScale.Increase(_settings.ZoomPercent));

    private void ZoomIdeOut() => ChangeIdeZoom(UiScale.Decrease(_settings.ZoomPercent));

    private void ResetIdeZoom() => ChangeIdeZoom(UiScale.DefaultPercent);

    private void ChangeIdeZoom(int percent)
    {
        var next = UiScale.Clamp(percent);
        if (next == _settings.ZoomPercent)
        {
            return;
        }

        _settings.ZoomPercent = next;
        ResultGridView.ZoomPercent = next;
        SchemaTree.ZoomPercent = next;
        _grid.ApplyDensity();
        _tree.ApplyZoom();
        _settings.Save();
        SetStatus("IDE 缩放 " + next + "%");
    }
}
