using System.Globalization;
using AvaloniaEdit;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// Workspace 四批次（搜索上下文 / 变更集 / 书签类型 / 收藏）对外壳的最小接线：
/// 回读包装、面板打开与动作回调。外壳私有成员仍由 <see cref="ShellWindow"/> 本体持有，
/// 这里只通过 partial 补充调用入口，避免在主窗口文件里堆叠面板装配代码。
/// </summary>
internal sealed partial class ShellWindow
{
    private FavoritesModel? _favoritesModel;

    internal UsageHighlightController UsageController => _usageController;

    internal SearchPalette SearchPaletteForTest => _search;

    internal TextEditor EditorForTest => _editor;

    internal FavoritesModel FavoritesModelForTest => _favoritesModel ??= new FavoritesModel(_settings);

    internal async Task<(bool Ok, string Message)> SubmitPendingAsync()
    {
        var had = ActiveGrid.HasEdits;
        if (!had)
        {
            return (false, Ui.T("No Pending Changeset"));
        }

        // 活动页可能是表数据页（TableDocument），它的待提交改动走文档自己的提交链路；
        // 查询结果页才走控制台结果网格的提交链路。两条链路写库后都会重新取数。
        if (CurrentTableDoc is { } document)
        {
            await document.DebugCommitAsync();
        }
        else
        {
            await CommitEditsAsync();
        }

        var cleared = !ActiveGrid.HasEdits;
        SetStatus(cleared ? Ui.T("Pending Persisted") : Ui.T("Pending Not Written Back"), error: !cleared);
        return cleared ? (true, Ui.T("Pending Persisted")) : (false, Ui.T("Submit Incomplete"));
    }

    internal (bool Ok, string Message) RevertPendingRecord(ChangeRecord record)
    {
        ActiveGrid.ClearEdits();
        if (CurrentTableDoc is { } document)
        {
            document.RefreshEditBar();
        }
        else
        {
            UpdateEditBar();
        }

        SetStatus(Ui.T("Pending Changes Reverted"));
        return (true, Ui.T("Pending Reverted Detail", record.Display));
    }

    internal void OpenFavorite(FavoriteTarget target)
    {
        if (target.Kind is FavoriteKind.Table or "view")
        {
            OpenTable(target.Container, target.Name);
        }
        else
        {
            ShowDefinition(new ObjectRef(target.Container, target.Name, target.Kind));
        }
    }

    internal FavoriteTarget? CurrentFavoriteSelection()
    {
        var selected = _tree.SelectedObject;
        if (selected is null)
        {
            return null;
        }

        var kind = selected.Kind.ToLowerInvariant() switch
        {
            "view" => FavoriteKind.Table,
            "table" => FavoriteKind.Table,
            "function" or "procedure" or "routine" => FavoriteKind.Routine,
            _ => FavoriteKind.Routine,
        };
        return new FavoriteTarget(kind, selected.Container, selected.Name, selected.Name);
    }

    internal List<ChangeRecord> CollectPendingChanges()
    {
        var grid = ActiveGrid;
        var records = new List<ChangeRecord>();
        var index = 0;
        foreach (var (_, cells) in grid.PendingEdits())
        {
            var summary = string.Join(", ", cells.Select(pair => "列" + pair.Key + "=" + Convert.ToString(pair.Value, CultureInfo.InvariantCulture)));
            records.Add(new ChangeRecord(
                "pending-" + index,
                ChangeStage.Pending,
                grid.TargetSchema,
                grid.TargetTable,
                summary,
                DebugBuildDmlPreview(),
                cells.Count,
                "pending",
                DateTimeOffset.Now));
            index++;
        }

        return records;
    }

    internal void ShowChangesetPanel()
    {
        var panel = new ChangesetPanel(
            CollectPendingChanges,
            SubmitPendingAsync,
            RevertPendingRecord,
            message => SetStatus(message));
        panel.Show(this);
    }

    internal void ShowDataSourceHistoryPanel()
    {
        var panel = new DataSourceHistoryPanel(
            _fileHistory,
            () => _filePath,
            () => _editor.Text ?? string.Empty,
            content =>
            {
                _editor.Text = content;
                return Task.CompletedTask;
            },
            RestoreHistoryAsNewAsync,
            message => SetStatus(message));
        panel.Show(this);
    }

    /// <summary>历史版本还原到新页签：源文件已不存在时只能走这条路径，新页签带“历史还原”标题。</summary>
    internal Task RestoreHistoryAsNewAsync(string content)
    {
        AddQueryTab();
        _editor.Text = content;
        if (_activeQuery is not null)
        {
            var source = Path.GetFileName(_filePath) ?? "history";
            _activeQuery.Title = Ui.T("History Restore Title", source);
            if (_activeQuery.HeaderText is { } label)
            {
                label.Text = _activeQuery.Title;
            }
        }

        return Task.CompletedTask;
    }

    internal void ShowFavoritesToolWindow()
    {
        var panel = new FavoritesToolWindow(
            FavoritesModelForTest,
            CurrentFavoriteSelection,
            OpenFavorite);
        panel.Show(this);
    }

    internal void ShowBookmarkTypeManagerPanel() => new BookmarkTypeManagerPanel().Show(this);

    internal void HighlightUsageInFile()
    {
        UsageController.Context = _search.TextContext;
        var count = UsageController.HighlightActiveUsage();
        SetStatus(Ui.T("Highlighted Usages", count));
    }
}
