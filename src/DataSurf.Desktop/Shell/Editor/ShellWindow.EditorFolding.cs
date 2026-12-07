using AvaloniaEdit.Folding;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 代码折叠接线：按 <see cref="SqlFoldRegions"/> 算出的括号块、BEGIN/END、CASE/END、WITH 块
/// 安装折叠区；折叠状态按行号记在当前查询页上，切页签再切回来仍然保持。
/// </summary>
internal sealed partial class ShellWindow
{
    private FoldingManager? _foldingManager;

    /// <summary>按当前编辑器文本重建折叠区，并恢复本页保存的折叠状态。</summary>
    internal void RebuildEditorFoldings()
    {
        if (!_settings.FoldingEnabled)
        {
            if (_foldingManager is not null)
            {
                FoldingManager.Uninstall(_foldingManager);
                _foldingManager = null;
            }

            return;
        }

        var text = _editor.Text ?? string.Empty;
        var regions = SqlFoldRegions.Build(text);
        var folds = regions
            .Select(static region => new NewFolding(region.Start, Math.Max(region.End + 1, region.Start + 1)))
            .ToList();

        _foldingManager ??= FoldingManager.Install(_editor.TextArea);
        _foldingManager.UpdateFoldings(folds, -1);
        RestoreFoldState();
    }

    /// <summary>把当前折叠状态记到活动查询页；切页签前调用。</summary>
    internal void SaveFoldState()
    {
        if (_activeQuery is null || _foldingManager is null)
        {
            return;
        }

        _activeQuery.ClosedFoldLines.Clear();
        foreach (var section in _foldingManager.AllFoldings.Where(static section => section.IsFolded))
        {
            var line = _editor.Document.GetLineByOffset(section.StartOffset).LineNumber;
            _activeQuery.ClosedFoldLines.Add(line);
        }
    }

    private void RestoreFoldState()
    {
        if (_activeQuery is null || _foldingManager is null)
        {
            return;
        }

        foreach (var section in _foldingManager.AllFoldings)
        {
            var line = _editor.Document.GetLineByOffset(section.StartOffset).LineNumber;
            section.IsFolded = _activeQuery.ClosedFoldLines.Contains(line);
        }
    }

    /// <summary>自检用：当前折叠区数量。</summary>
    internal int EditorFoldingCountForTest => _foldingManager is null ? 0 : _foldingManager.AllFoldings.Count();
}
