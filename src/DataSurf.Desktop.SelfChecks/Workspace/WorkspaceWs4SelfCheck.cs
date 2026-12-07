using System.Text;
using Avalonia;
using Avalonia.Media.Imaging;
using DataSurf.Core.History;

namespace DataSurf.Desktop.SelfChecks.Workspace;

/// <summary>
/// Workspace 域四个批次无人值守自检：搜索上下文（范围 + 文本上下文 + 文件内高亮回写）、
/// 变更集、书签类型、收藏对象。门控 <c>DS_UI_WS4=1</c>。
/// 输出一行 <c>WS4 searchctx=1 changes=1 bookmarktype=1 favorites=1</c> 与明细计数；
/// 截图走 DS_UI_WS4_SHOT（回退 DS_UI_SHOT）。
/// </summary>
internal static class WorkspaceWs4SelfCheck
{
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var searchctx = 0;
        var changes = 0;
        var bookmarktype = 0;
        var favorites = 0;

        var scopeDetail = await CheckSearchContextAsync(window);
        searchctx = scopeDetail.Ok ? 1 : 0;

        var changesDetail = await CheckChangesAsync(window);
        changes = changesDetail.Ok ? 1 : 0;

        var bookmarkDetail = CheckBookmarkType();
        bookmarktype = bookmarkDetail.Ok ? 1 : 0;

        var favoritesDetail = CheckFavorites(window);
        favorites = favoritesDetail.Ok ? 1 : 0;

        Console.WriteLine(
            "WS4 searchctx=" + searchctx
            + " changes=" + changes
            + " bookmarktype=" + bookmarktype
            + " favorites=" + favorites
            + " scope=" + scopeDetail.Detail
            + " changeset=" + changesDetail.Detail
            + " bookmark=" + bookmarkDetail.Detail
            + " favorites=" + favoritesDetail.Detail);

        await CaptureAsync(window);
    }

    private static async Task<(bool Ok, string Detail)> CheckSearchContextAsync(ShellWindow window)
    {
        var palette = window.SearchPaletteForTest;
        var entries = new[]
        {
            new SearchEntry("对象", "t1", "demo · 表", () => { }) { Container = "demo" },
            new SearchEntry("对象", "t2", "demo · 表", () => { }) { Container = "demo" },
            new SearchEntry("对象", "t3", "public · 表", () => { }) { Container = "public" },
            new SearchEntry("文档", "查询 1", "未保存", () => { }),
        };
        palette.SetEntries(entries);
        palette.SetScopeContext(new SearchScopeContext
        {
            CurrentSchema = "demo",
            CurrentObjectName = "t1",
            CurrentFileTitle = "查询 1",
        });
        palette.RefreshForTest();

        palette.SetScopeForTest(SearchScope.WholeDatabase);
        var whole = palette.FilteredCountForTest;
        palette.SetScopeForTest(SearchScope.CurrentSchema);
        var bySchema = palette.FilteredCountForTest;
        palette.SetScopeForTest(SearchScope.CurrentObject);
        var byObject = palette.FilteredCountForTest;
        palette.SetScopeForTest(SearchScope.CurrentFile);
        var byFile = palette.FilteredCountForTest;

        palette.SetScopeContext(new SearchScopeContext());
        palette.RefreshForTest();
        palette.SetScopeForTest(SearchScope.CurrentSchema);
        var missingHint = palette.ScopeHintForTest;
        var missingCount = palette.FilteredCountForTest;

        var sample = "-- active flag\nselect active, 'active' from t where active = 1;";
        var anywhere = SearchContextModel.FilterOccurrences(sample, "active", SearchTextContext.Anywhere).Count;
        var inComments = SearchContextModel.FilterOccurrences(sample, "active", SearchTextContext.InComments).Count;
        var inStrings = SearchContextModel.FilterOccurrences(sample, "active", SearchTextContext.InStringLiterals).Count;
        var exceptComments = SearchContextModel.FilterOccurrences(sample, "active", SearchTextContext.ExceptComments).Count;
        var exceptStrings = SearchContextModel.FilterOccurrences(sample, "active", SearchTextContext.ExceptStringLiterals).Count;
        var exceptBoth = SearchContextModel.FilterOccurrences(sample, "active", SearchTextContext.ExceptCommentsAndStringLiterals).Count;

        var controller = window.UsageController;
        var editor = window.EditorForTest;
        var savedText = editor.Text;
        editor.Text = sample;
        controller.Context = SearchTextContext.Anywhere;
        var highlighted = controller.HighlightForTest("active");
        controller.ClearHighlight();
        editor.Text = savedText;

        var scopeOk = whole == 4 && bySchema == 2 && byObject == 1 && byFile == 1
                      && missingHint is not null && missingCount == 0;
        var contextOk = anywhere == 4 && inComments == 1 && inStrings == 1
                        && exceptComments == 3 && exceptStrings == 3 && exceptBoth == 2;
        var highlightOk = highlighted == 4;

        var detail = "whole=" + whole + " schema=" + bySchema + " object=" + byObject
                     + " file=" + byFile + " miss=" + missingCount
                     + " ctx(" + anywhere + "/" + inComments + "/" + inStrings + "/"
                     + exceptComments + "/" + exceptStrings + "/" + exceptBoth + ")"
                     + " hl=" + highlighted;
        return (scopeOk && contextOk && highlightOk, detail);
    }

    private static async Task<(bool Ok, string Detail)> CheckChangesAsync(ShellWindow window)
    {
        var panel = new ChangesetPanel(
            window.CollectPendingChanges,
            window.SubmitPendingAsync,
            window.RevertPendingRecord,
            _ => { });
        panel.Refresh();
        var pending = panel.PendingCountForTest;
        var submitted = panel.SubmittedCountForTest;

        // 没有待提交改动时不触库提交，避免污染探针库；只校验撤销回调在空集合下安全返回。
        var (revertOk, revertMessage) = panel.RevertSelectedForTest();

        var tempRoot = Path.Combine(Path.GetTempPath(), "ds-ws4-history-" + Guid.NewGuid().ToString("N")[..8]);
        var store = new FileHistoryStore(tempRoot);
        var histPath = Path.Combine(tempRoot, "probe.sql");
        Directory.CreateDirectory(tempRoot);
        store.Snapshot(histPath, "select 1;", DateTimeOffset.Now);
        await Task.Delay(15);
        store.Snapshot(histPath, "select 1;\nselect 2;", DateTimeOffset.Now);

        File.WriteAllText(histPath, "select 1;");
        var history = new DataSourceHistoryPanel(
            store,
            () => histPath,
            () => File.Exists(histPath) ? File.ReadAllText(histPath) : string.Empty,
            content => { File.WriteAllText(histPath, content); return Task.CompletedTask; },
            content => { File.WriteAllText(histPath, content); return Task.CompletedTask; },
            _ => { });
        history.LoadForTest();
        var versions = history.VersionCountForTest;
        history.SelectForTest(0);
        await history.RestoreCurrentForTestAsync();
        history.ClearHistoryForTest();
        var afterClear = store.List(histPath).Count;

        try
        {
            Directory.Delete(tempRoot, recursive: true);
        }
        catch (IOException)
        {
            // 临时目录删不掉不影响判定
        }

        var ok = versions == 2 && afterClear == 0 && revertMessage is not null;
        var detail = "pending=" + pending + " submitted=" + submitted + " versions=" + versions
                     + " afterClear=" + afterClear + " revert=" + (revertOk ? "ok" : "noop");
        return (ok, detail);
    }

    private static (bool Ok, string Detail) CheckBookmarkType()
    {
        var model = BookmarkTypeModel.Default;
        var before = model.Types.Count;

        var created = model.Create("ws4_test", "#123456", "自检分组");
        var createdOk = created is not null;
        var renameOk = created is not null && model.Rename(created.Id, "ws4_renamed");
        var colorOk = created is not null && model.SetColor(created.Id, "#654321");
        var groupOk = created is not null && model.SetGroup(created.Id, "改分组");
        var protectedDeleteFails = !model.Delete(BookmarkTypeRecord.DefaultId);

        var sample = new BookmarkEntry("行内", "x", 1, "select 1");
        var assigned = created is not null ? model.AssignType(sample, created.Id) : sample;
        var assignOk = assigned.TypeId == created?.Id && assigned.TypeColor == "#654321" && assigned.Group == "改分组";

        var deleteOk = created is not null && model.Delete(created.Id);
        var after = model.Types.Count;

        var ok = createdOk && renameOk && colorOk && groupOk && protectedDeleteFails && assignOk && deleteOk && after == before;
        var detail = "types=" + before + "->" + after + " assign=" + (assignOk ? "ok" : "fail");
        return (ok, detail);
    }

    private static (bool Ok, string Detail) CheckFavorites(ShellWindow window)
    {
        var model = window.FavoritesModelForTest;
        var target = new FavoriteTarget(FavoriteKind.Table, "demo", "t1", "t1");
        var added = model.Add(target);
        var contains = model.Contains(FavoriteKind.Table, "demo", "t1");
        var duplicate = !model.Add(target);
        var removed = model.Remove(target);
        var refsPersisted = model.All.Count == 0;

        var ok = added && contains && duplicate && removed && refsPersisted;
        var detail = "refs=" + model.All.Count + " add=" + added + " dup=" + duplicate + " remove=" + removed;
        return (ok, detail);
    }

    private static async Task CaptureAsync(ShellWindow window)
    {
        var shot = Environment.GetEnvironmentVariable("DS_UI_WS4_SHOT")
                   ?? Environment.GetEnvironmentVariable("DS_UI_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            return;
        }

        await Task.Delay(500);
        const int width = 1440;
        const int height = 900;
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        bitmap.Render(window);
        bitmap.Save(shot, PngBitmapEncoderOptions.Default);
        Console.WriteLine("WS4_SHOT=" + shot + " " + width + "x" + height);
    }
}
