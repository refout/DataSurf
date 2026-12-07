using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 查询文件的打开、保存、版本历史与恢复快照。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>打开 .sql：读进编辑器并记住路径，之后保存写回同一个文件。</summary>
    private async Task OpenFileAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "打开 SQL 文件",
            AllowMultiple = false,
            FileTypeFilter = new[] { SqlFileType() },
        });
        if (files.Count == 0)
        {
            return;
        }

        var path = files[0].TryGetLocalPath();
        if (path is null)
        {
            SetStatus("打开失败：拿不到本地路径", error: true);
            return;
        }

        await LoadFileAsync(path);
    }

    private async Task LoadFileAsync(string path)
    {
        try
        {
            var text = await File.ReadAllTextAsync(path);
            ShowQueryEditor();
            SetSql(text);
            _filePath = path;
            _savedText = text;
            _fileStamp = File.GetLastWriteTimeUtc(path);
            UpdateFileTitle();
            SetStatus("已打开 " + Path.GetFileName(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus("打开失败：" + ex.Message, error: true);
        }
    }

    /// <summary>保存当前编辑器内容；没有路径或另存为时先问路径。</summary>
    private async Task SaveFileAsync(bool saveAs)
    {
        var path = _filePath;
        if (saveAs || path is null)
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "保存 SQL 文件",
                SuggestedFileName = path is null ? "query.sql" : Path.GetFileName(path),
                DefaultExtension = "sql",
                FileTypeChoices = new[] { SqlFileType() },
            });
            if (file is null)
            {
                return;
            }

            path = file.TryGetLocalPath();
        }

        if (path is null)
        {
            SetStatus("保存失败：拿不到本地路径", error: true);
            return;
        }

        try
        {
            var text = _editor.Text ?? string.Empty;
            await File.WriteAllTextAsync(path, text);
            _filePath = path;
            _savedText = text;
            _fileStamp = File.GetLastWriteTimeUtc(path);
            UpdateFileTitle();
            _fileHistory.Snapshot(path, text, DateTimeOffset.Now);
            _editorHistory.Snapshot(CurrentHistorySource(), text);
            SetStatus("已保存 " + Path.GetFileName(path)
                      + (_fileHistory.LastWriteError is null ? string.Empty : "（历史快照没写成）"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus("保存失败：" + ex.Message, error: true);
        }
    }

    /// <summary>保存所有已绑定磁盘路径的查询页；未命名页跳过并报数量。</summary>
    private async Task SaveAllAsync()
    {
        StashActiveQuery();
        var saved = 0;
        var failed = 0;
        foreach (var doc in _queryDocs)
        {
            if (doc.FilePath is null)
            {
                continue;
            }

            try
            {
                await File.WriteAllTextAsync(doc.FilePath, doc.Text);
                doc.SavedText = doc.Text;
                doc.FileStamp = File.GetLastWriteTimeUtc(doc.FilePath);
                _fileHistory.Snapshot(doc.FilePath, doc.Text, DateTimeOffset.Now);
                _editorHistory.Snapshot(doc.FilePath, doc.Text);
                saved++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failed++;
            }
        }

        if (_activeQuery?.FilePath is not null)
        {
            _savedText = _activeQuery.Text;
        }

        UpdateFileTitle();
        var skipped = _queryDocs.Count(static doc => doc.FilePath is null);
        SetStatus("已保存 " + saved + " 个文件"
                  + (skipped > 0 ? "，跳过 " + skipped + " 个未命名页" : string.Empty)
                  + (failed > 0 ? "，失败 " + failed + " 个" : string.Empty),
            error: failed > 0);
    }

    private async Task ReloadFileFromDiskAsync()
    {
        if (_filePath is null)
        {
            SetStatus("当前页没有磁盘文件", error: true);
            return;
        }

        if (HasUnsavedChanges && TopLevel.GetTopLevel(this) is Window owner)
        {
            var confirmed = await DropConfirmWindow.ShowAsync(
                owner,
                "重新载入",
                "放弃未保存的改动并重新读取磁盘？",
                Path.GetFileName(_filePath),
                "重新载入后，编辑器内容会被磁盘上的版本覆盖。");
            if (!confirmed)
            {
                return;
            }
        }

        try
        {
            var text = await File.ReadAllTextAsync(_filePath);
            _editor.Text = text;
            _savedText = text;
            _fileStamp = File.GetLastWriteTimeUtc(_filePath);
            UpdateFileTitle();
            SetStatus("已从磁盘重新载入 " + Path.GetFileName(_filePath));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus("重新载入失败：" + ex.Message, error: true);
        }
    }

    private async Task CopyFilePathAsync()
    {
        if (_filePath is null)
        {
            SetStatus("当前页没有磁盘文件", error: true);
            return;
        }

        var copied = await ClipboardText.SetAsync(this, _filePath);
        SetStatus(copied ? "已复制文件路径" : "复制失败：剪贴板不可用", error: !copied);
    }

    private void RevealFileInExplorer()
    {
        if (_filePath is null || !File.Exists(_filePath))
        {
            SetStatus("当前页没有可定位的磁盘文件", error: true);
            return;
        }

        try
        {
            if (OperatingSystem.IsWindows())
            {
                Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + _filePath + "\"")
                {
                    UseShellExecute = true,
                });
            }
            else if (OperatingSystem.IsMacOS())
            {
                Process.Start(new ProcessStartInfo("open", "-R \"" + _filePath + "\"")
                {
                    UseShellExecute = true,
                });
            }
            else
            {
                Process.Start(new ProcessStartInfo("xdg-open", Path.GetDirectoryName(_filePath) ?? ".")
                {
                    UseShellExecute = true,
                });
            }

            SetStatus("已在文件管理器中定位");
        }
        catch (Exception ex)
        {
            SetStatus("定位失败：" + ex.Message, error: true);
        }
    }

    private void DuplicateCurrentDocument()
    {
        if (_activeQuery is null)
        {
            SetStatus("当前没有查询页", error: true);
            return;
        }

        StashActiveQuery();
        var index = AttachQueryDocument(new QueryDocument
        {
            Title = _activeQuery.Title + " 副本",
            Text = _editor.Text ?? string.Empty,
        });
        ShowDocument(index);
        SetStatus("已复制当前查询页");
    }

    private async Task NewQueryFromClipboardAsync()
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null)
        {
            SetStatus("剪贴板不可用", error: true);
            return;
        }

        string? text;
        try
        {
            text = await clipboard.TryGetTextAsync();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            SetStatus("读取剪贴板失败：" + ex.Message, error: true);
            return;
        }

        if (string.IsNullOrEmpty(text))
        {
            SetStatus("剪贴板里没有文本");
            return;
        }

        CreateQueryFromText(text);
        SetStatus("已从剪贴板新建查询页");
    }

    private void CreateQueryFromText(string text)
    {
        AddQueryTab();
        _editor.Text = text;
        _editor.TextArea.Caret.Offset = text.Length;
    }

    /// <summary>本地历史窗口：当前编辑器内容作为 diff 的“现在”。</summary>
    private async Task ShowFileHistoryAsync()
    {
        if (_filePath is null)
        {
            SetStatus("先保存一次文件，本地历史按文件留快照", error: true);
            return;
        }

        var window = new FileHistoryWindow(
            _fileHistory,
            _filePath,
            () => _editor.Text ?? string.Empty,
            RestoreFileVersionAsync);
        _historyWindow = window;
        await window.ShowDialog(this);
        _historyWindow = null;
    }

    /// <summary>恢复：先把当前内容留一份快照，再写回所选版本并保存。</summary>
    private async Task RestoreFileVersionAsync(string content)
    {
        if (_filePath is null)
        {
            return;
        }

        _fileHistory.Snapshot(_filePath, _editor.Text ?? string.Empty, DateTimeOffset.Now);
        _editor.Text = content;
        await SaveFileAsync(saveAs: false);
        UpdateFileTitle();
        SetStatus("已恢复版本，当前内容也已留档");
    }

    private void UpdateFileTitle()
    {
        Title = _filePath is null ? "DataSurf" : "DataSurf — " + Path.GetFileName(_filePath);
        if (_activeQuery is { HeaderText: not null })
        {
            RefreshQueryHeader(_activeQuery);
        }
    }

    /// <summary>页签标题：固定标记 + 文件名或页名；缩短开关下超长标题截断。</summary>
    private void RefreshQueryHeader(QueryDocument doc)
    {
        if (doc.HeaderText is not { } label)
        {
            return;
        }

        var title = doc.FilePath is null ? doc.Title : Path.GetFileName(doc.FilePath);
        if (_shortenTabTitles && title.Length > ShortenTabTitleMax)
        {
            title = title[..ShortenTabTitleMax] + "…";
        }

        label.Text = doc.Pinned ? "📌 " + title : title;
    }

    /// <summary>自检用：按路径打开、保存，避免依赖文件选择框。</summary>
    internal async Task OpenFileForTestAsync(string path) => await LoadFileAsync(path);

    internal async Task SaveFileForTestAsync(string path)
    {
        _filePath = path;
        await SaveFileAsync(saveAs: false);
        Console.WriteLine("FILE_SAVE " + path + " " + (File.Exists(path) ? "PASS" : "FAIL"));
    }

    /// <summary>为 true 时编辑器里有没落盘的改动。</summary>
    internal bool HasUnsavedChanges => !string.Equals(_editor.Text ?? string.Empty, _savedText, StringComparison.Ordinal);

    /// <summary>自检：写三次不同内容再开历史窗口，验证列表、diff 与恢复按钮。</summary>
    internal async Task FileHistoryForTestAsync(string path)
    {
        _editor.Text = "-- v1\nselect 1;\n";
        await SaveFileForTestAsync(path);
        _editor.Text = "-- v1\nselect 1;\nselect 2;\n";
        await SaveFileForTestAsync(path);
        _editor.Text = "-- v1\nselect 1;\nselect 2;\nselect 3;\n";
        await SaveFileForTestAsync(path);
        _editor.Text = "-- v1\nselect 1;\nselect 3;\n";

        var window = new FileHistoryWindow(
            _fileHistory,
            path,
            () => _editor.Text ?? string.Empty,
            content =>
            {
                _editor.Text = content;
                return Task.CompletedTask;
            });
        _historyWindow = window;
        window.Show(this);
        await Task.Delay(400);
        window.SelectForTest(0);
        Console.WriteLine("FHIST_WINDOW=" + window.Title + " " + window.Bounds.Width + "x" + window.Bounds.Height);
        if (Environment.GetEnvironmentVariable("DS_UI_FHIST_SHOT") is { Length: > 0 } shot)
        {
            var width = (int)Math.Max(window.Bounds.Width, 320);
            var height = (int)Math.Max(window.Bounds.Height, 240);
            using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
            bitmap.Render(window);
            bitmap.Save(shot, PngBitmapEncoderOptions.Default);
            Console.WriteLine("FHIST_SHOT=" + shot);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_FHIST_RESTORE") == "1")
        {
            var versions = _fileHistory.List(path);
            var oldest = _fileHistory.Read(path, versions[^1].Id) ?? string.Empty;
            window.Close();
            await RestoreFileVersionAsync(oldest);
            var restored = File.ReadAllText(path);
            Console.WriteLine("FHIST_RESTORE=" + (restored == oldest ? "PASS" : "FAIL")
                              + " VERSIONS=" + _fileHistory.List(path).Count);
        }
    }

    /// <summary>自检用：新建查询页并写入一段文本，返回页签序号。</summary>
    internal int AddQueryTabForTest(string text)
    {
        var index = AddQueryTab();
        if (!string.IsNullOrEmpty(text))
        {
            SetSql(text);
        }

        return index;
    }

    /// <summary>调试用：当前页签总数。</summary>
    internal int DocumentTabCount => _docOrder.Count;

    private HashSet<int> ActiveBookmarks()
    {
        if (_activeQuery is null)
        {
            return new HashSet<int>();
        }

        if (!_bookmarks.TryGetValue(_activeQuery, out var lines))
        {
            lines = new HashSet<int>();
            _bookmarks[_activeQuery] = lines;
        }

        return lines;
    }

    private void ToggleBookmark()
    {
        if (_activeQuery is null)
        {
            SetStatus("表数据页不能加书签", error: true);
            return;
        }

        var line = _editor.TextArea.Caret.Line;
        var lines = ActiveBookmarks();
        var added = lines.Add(line);
        if (!added)
        {
            lines.Remove(line);
        }

        RefreshBookmarks();
        SetStatus(added ? "已加书签：第 " + line + " 行" : "已移除书签：第 " + line + " 行");
    }

    private void RefreshBookmarks()
    {
        _bookmarkColorizer.SetLines(ActiveBookmarkLines());
        _bookmarkMargin.InvalidateVisual();
        _editor.TextArea.TextView.InvalidateVisual();
    }

    private void GoToAdjacentBookmark(bool forward)
    {
        var lines = ActiveBookmarks();
        if (lines.Count == 0)
        {
            SetStatus("当前页没有书签");
            return;
        }

        var current = _editor.TextArea.Caret.Line;
        var ordered = lines.OrderBy(item => item).ToList();
        var target = forward
            ? ordered.FirstOrDefault(item => item > current, ordered[0])
            : ordered.LastOrDefault(item => item < current, ordered[^1]);
        _editor.TextArea.Caret.Line = target;
        _editor.TextArea.Caret.Column = 1;
        _editor.TextArea.Caret.BringCaretToView();
        _editor.Focus();
        SetStatus("书签：第 " + target + " 行");
    }

    private void ClearBookmarks()
    {
        if (_activeQuery is not null)
        {
            _bookmarks.Remove(_activeQuery);
        }

        RefreshBookmarks();
        SetStatus("当前页书签已清除");
    }

    private Dictionary<int, int> ActiveSlots()
    {
        if (_activeQuery is null)
        {
            return new Dictionary<int, int>();
        }

        if (!_bookmarkSlots.TryGetValue(_activeQuery, out var slots))
        {
            slots = new Dictionary<int, int>();
            _bookmarkSlots[_activeQuery] = slots;
        }

        return slots;
    }

    private IReadOnlyCollection<int> ActiveBookmarkLines()
    {
        var lines = new HashSet<int>(ActiveBookmarks());
        foreach (var line in ActiveSlots().Values)
        {
            lines.Add(line);
        }

        foreach (var entry in ActiveBookmarkSlots().Values)
        {
            lines.Add(entry.Line);
        }

        return lines;
    }

    private void SetBookmarkSlot(int slot)
    {
        if (_activeQuery is null)
        {
            SetStatus("表数据页不能加书签", error: true);
            return;
        }

        ActiveSlots()[slot] = _editor.TextArea.Caret.Line;
        RefreshBookmarks();
        SetStatus("书签 " + slot + " → 第 " + _editor.TextArea.Caret.Line + " 行");
    }

    private void GoToBookmarkSlot(int slot)
    {
        if (!ActiveSlots().TryGetValue(slot, out var line))
        {
            SetStatus("书签 " + slot + " 未设置");
            return;
        }

        _editor.TextArea.Caret.Line = Math.Clamp(line, 1, _editor.Document.LineCount);
        _editor.TextArea.Caret.Column = 1;
        _editor.TextArea.Caret.BringCaretToView();
        _editor.Focus();
        SetStatus("跳到书签 " + slot);
    }

    private void ClearBookmarkSlots()
    {
        if (_activeQuery is not null)
        {
            _bookmarkSlots.Remove(_activeQuery);
        }

        RefreshBookmarks();
        SetStatus("编号书签已清除");
    }

    private void ShowBookmarkSlots()
    {
        var slots = ActiveSlots().OrderBy(pair => pair.Key).ToList();
        var text = slots.Count == 0
            ? "还没有编号书签。按 Ctrl+Shift+1 到 Ctrl+Shift+9 设置。"
            : string.Join(Environment.NewLine, slots.Select(pair =>
                "Ctrl+" + pair.Key + "  →  第 " + pair.Value + " 行  " +
                _editor.Document.GetText(_editor.Document.GetLineByNumber(
                    Math.Clamp(pair.Value, 1, _editor.Document.LineCount))).Trim()));
        _ = new InfoWindow("编号书签", slots.Count + " 个", text).ShowDialog(this);
    }

    private void ShowBookmarks()
    {
        var lines = ActiveBookmarks().OrderBy(item => item).ToList();
        var text = lines.Count == 0
            ? "当前页没有书签。按 F11 在当前行加书签。"
            : string.Join(Environment.NewLine, lines.Select(line =>
                "第 " + line + " 行  " + _editor.Document.GetText(_editor.Document.GetLineByNumber(line)).Trim()));
        _ = new InfoWindow("书签", lines.Count + " 个书签", text).ShowDialog(this);
    }
}
