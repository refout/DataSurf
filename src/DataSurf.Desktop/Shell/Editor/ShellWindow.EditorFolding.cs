using AvaloniaEdit.Folding;
using DataSurf.Desktop.Editors.Gutter;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 代码折叠接线：按 <see cref="SqlFoldRegions"/> 算出的括号块、BEGIN/END、CASE/END、WITH 块
/// 安装折叠区；折叠状态按行号记在当前查询页上，切页签再切回来仍然保持。
/// </summary>
internal sealed partial class ShellWindow
{
    private FoldingManager? _foldingManager;

    /// <summary>上一次实际生效的折叠开关；null 表示还没应用过。</summary>
    private bool? _foldingEnabledApplied;

    /// <summary>折叠边栏当前是否已装到编辑器上；设置页与自检共用这个口径。</summary>
    internal bool IsFoldingInstalled => _foldingManager is not null;

    /// <summary>当前折叠区数量；关闭折叠后应为 0。</summary>
    internal int InstalledFoldingCount => _foldingManager is null ? 0 : _foldingManager.AllFoldings.Count();

    /// <summary>
    /// 设置保存后立即对齐折叠开关：开关值变了就重建/卸载折叠区，不等重开文档或诊断定时器。
    /// 开关没变时不动，避免每次保存设置都把当页折叠状态打乱。
    /// </summary>
    internal void ApplyFoldingSettings()
    {
        if (_foldingEnabledApplied == _settings.FoldingEnabled)
        {
            return;
        }

        _foldingEnabledApplied = _settings.FoldingEnabled;
        RebuildEditorFoldings();
    }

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
        ReplaceWithCompactFoldingMargin();
        _foldingManager.UpdateFoldings(folds, -1);
        RestoreFoldState();
    }

    /// <summary>把库默认的等比折叠列宽换成固定槽位的紧凑边栏，并补齐 gutter 底色。</summary>
    private void ReplaceWithCompactFoldingMargin()
    {
        var margins = _editor.TextArea.LeftMargins;
        for (var i = 0; i < margins.Count; i++)
        {
            if (margins[i] is not FoldingMargin existing || existing is CompactFoldingMargin)
            {
                continue;
            }

            var compact = new CompactFoldingMargin { FoldingManager = _foldingManager };
            margins.RemoveAt(i);
            margins.Insert(i, compact);
            break;
        }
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

}
