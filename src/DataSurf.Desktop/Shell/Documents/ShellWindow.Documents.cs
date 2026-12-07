using Avalonia.Controls;
using Avalonia.Layout;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 查询文档与页签的增删切换、关闭策略、导航与书签。
/// </summary>
internal sealed partial class ShellWindow
{
    private void OpenTable(string container, string table) => _ = OpenTableDocumentAsync(container, table);

    /// <summary>
    /// 双击表/视图：开的是这张表的数据页，不是把 select 语句塞进编辑器。
    /// 同一张表已经开着就切过去，重复双击不会叠出一堆一样的页签。
    /// </summary>
    private async Task<TableDocument?> OpenTableDocumentAsync(
        string container,
        string table,
        string? keyColumn = null,
        object? keyValue = null)
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("尚未连接");
            return null;
        }

        SharedObjectHistory.Instance.Record(new ObjectTarget(container, table));

        var key = string.IsNullOrEmpty(container) ? table : container + "." + table;
        var existing = _tableDocs.FindIndex(doc => string.Equals(doc.Key, key, StringComparison.Ordinal));
        if (existing >= 0)
        {
            ShowDocument(_docOrder.IndexOf(_tableDocs[existing]));
            if (keyColumn is not null)
            {
                _tableDocs[existing].FilterToKey(keyColumn, keyValue);
            }

            return _tableDocs[existing];
        }

        var document = new TableDocument(session, container, table, _settings.DefaultRowLimit);
        document.StatusSink = message => SetStatus(message);
        document.ForeignKeyJumpRequested += (foreignKey, value) => _ = JumpToForeignKeyAsync(foreignKey, value);
        document.SqlRequested += sql => _ = RunSqlInNewTabAsync(sql);
        document.ExportRequested += (format, result) => _ = ExportAsync(format, result);
        document.DdlRequested += () => _ = ShowTableDdlAsync(container, table);
        // 表数据页网格复用与控制台结果网格同一组外壳处理器：事件直连，不复制第二套实现。
        document.Grid.DumpRequested += (_, _) => _ = OpenGridDumpAsync();
        document.Grid.AddColumnRequested += (_, _) => _ = OpenGridAddColumnAsync();
        document.Grid.ImportCsvRequested += (_, _) => _ = OpenGridCsvImportAsync();
        document.Grid.ColumnOptionsRequested += (_, _) => _ = OpenGridColumnOptionsAsync();
        _tableDocs.Add(document);
        _docOrder.Add(document);
        _docHost.Children.Add(document);

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Icons.View("table", 13, Palette.Muted),
                new TextBlock
                {
                    Text = table,
                    FontSize = 12,
                    Foreground = Palette.TextStrong,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            },
        };

        var index = _docTabs.Add(header, closable: true);
        _docTabs.Select(index, raise: false);
        ShowDocument(index);
        SetStatus("正在读取 " + key);
        await document.ReloadAsync();
        SetStatus("已打开 " + key + " · " + document.RowSummary);
        if (keyColumn is not null)
        {
            document.FilterToKey(keyColumn, keyValue);
        }

        return document;
    }

    /// <summary>外键跳转：打开被引用的表并只留被引用的行。</summary>
    private async Task JumpToForeignKeyAsync(ForeignKeyInfo foreignKey, object? value)
    {
        SetStatus("外键跳转 " + foreignKey.RefContainer + "." + foreignKey.RefTable
                  + " · " + foreignKey.RefColumn + " = " + value);
        await OpenTableDocumentAsync(foreignKey.RefContainer, foreignKey.RefTable, foreignKey.RefColumn, value);
    }

    /// <summary>无人值守复核用：等价于在左树里双击一张表。</summary>
    internal Task<TableDocument?> OpenTableDocumentForTestAsync(string schema, string table) =>
        OpenTableDocumentAsync(schema, table);

    /// <summary>文档页切换：按 _docOrder 里的顺序显示查询编辑器或某个数据页。</summary>
    private void ShowDocument(int index)
    {
        if (index < 0 || index >= _docOrder.Count)
        {
            return;
        }

        _docTabs.Select(index, raise: false);
        if (_emptyDoc is not null)
        {
            _emptyDoc.IsVisible = false;
        }

        var doc = _docOrder[index];
        var query = doc is QueryDocument;

        if (query && !ReferenceEquals(doc, _activeQuery))
        {
            StashActiveQuery();
            LoadQueryDocument((QueryDocument)doc);
        }
        else if (!query)
        {
            StashActiveQuery();
        }

        if (_queryDoc is not null)
        {
            _queryDoc.IsVisible = query;
        }

        for (var i = 0; i < _docOrder.Count; i++)
        {
            if (_docOrder[i] is TableDocument table)
            {
                table.IsVisible = i == index;
            }
        }

        // 结果区只在查询页显示；表数据页要占满整高，不能留着查询结果那条 320px 的空槽。
        if (_resultPanel is not null)
        {
            _resultPanel.IsVisible = query;
        }

        if (_resultSplitter is not null)
        {
            _resultSplitter.IsVisible = query && !_resultCollapsed;
        }

        ApplyResultLayout();

        if (query)
        {
            _editor.Focus();
        }
    }

    /// <summary>把编辑器当前内容写回它所属的查询页。</summary>
    private void StashActiveQuery()
    {
        if (_activeQuery is null)
        {
            return;
        }

        SaveFoldState();
        _activeQuery.Text = _editor.Text ?? string.Empty;
        _activeQuery.FilePath = _filePath;
        _activeQuery.SavedText = _savedText;
        _activeQuery.FileStamp = _fileStamp;
    }

    /// <summary>把某个查询页的内容装进编辑器。</summary>
    private void LoadQueryDocument(QueryDocument doc)
    {
        _activeQuery = doc;
        _filePath = doc.FilePath;
        _savedText = doc.SavedText;
        _fileStamp = doc.FileStamp;
        _editor.Text = doc.Text;
        RebuildEditorFoldings();
        UpdateFileTitle();
    }

    /// <summary>新建一个空白查询页并切过去。</summary>
    private int AddQueryTab()
    {
        var doc = new QueryDocument { Title = "查询 " + (_queryDocs.Count + 1) };
        var index = AttachQueryDocument(doc);
        _editor.Text = string.Empty;
        _editor.Focus();
        return index;
    }

    /// <summary>把查询文档挂到页签条并切过去，恢复关闭页与新建共用。</summary>
    private int AttachQueryDocument(QueryDocument doc)
    {
        StashActiveQuery();

        var text = new TextBlock
        {
            Text = doc.Title,
            FontSize = 12,
            Foreground = Palette.TextStrong,
            VerticalAlignment = VerticalAlignment.Center,
        };
        doc.HeaderText = text;
        RefreshQueryHeader(doc);

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { text },
        };

        _queryDocs.Add(doc);
        _docOrder.Add(doc);
        var index = _docTabs.Add(header, closable: true);
        ShowDocument(index);
        return index;
    }

    /// <summary>关页时留一份快照，Ctrl+Shift+T 可以按后进先出恢复。</summary>
    private void RememberClosedDocument(QueryDocument query)
    {
        _closedDocuments.Insert(0, new QueryDocument
        {
            Title = query.Title,
            Text = query.Text,
            FilePath = query.FilePath,
            SavedText = query.SavedText,
            FileStamp = query.FileStamp,
        });
        if (_closedDocuments.Count > 10)
        {
            _closedDocuments.RemoveAt(_closedDocuments.Count - 1);
        }
    }

    private void ReopenClosedDocument()
    {
        if (_closedDocuments.Count == 0)
        {
            SetStatus("没有可恢复的查询页");
            return;
        }

        var closed = _closedDocuments[0];
        _closedDocuments.RemoveAt(0);
        var index = AttachQueryDocument(new QueryDocument
        {
            Title = closed.Title,
            Text = closed.Text,
            FilePath = closed.FilePath,
            SavedText = closed.SavedText,
            FileStamp = closed.FileStamp,
        });
        ShowDocument(index);
        SetStatus("已恢复 " + closed.Title);
    }

    private void CycleDocument(int delta)
    {
        if (_docOrder.Count < 2)
        {
            return;
        }

        var next = (_docTabs.SelectedIndex + delta + _docOrder.Count) % _docOrder.Count;
        ShowDocument(next);
    }

    private void TrackNavigationPoint()
    {
        if (_navRestoring || _activeQuery is null)
        {
            return;
        }

        var offset = _editor.TextArea.Caret.Offset;
        var line = _editor.TextArea.Caret.Line;
        if (offset == _navGuardOffset && line == _navGuardLine)
        {
            return;
        }

        _navGuardOffset = -1;
        _navGuardLine = -1;
        if (_navIndex >= 0 && _navIndex < _navPoints.Count)
        {
            var last = _navPoints[_navIndex];
            if (ReferenceEquals(last.Doc, _activeQuery) && last.Line == line)
            {
                return;
            }
        }

        if (_navIndex < _navPoints.Count - 1)
        {
            _navPoints.RemoveRange(_navIndex + 1, _navPoints.Count - _navIndex - 1);
        }

        _navPoints.Add((_activeQuery, line, _editor.TextArea.Caret.Column));
        if (_navPoints.Count > 100)
        {
            _navPoints.RemoveAt(0);
        }

        _navIndex = _navPoints.Count - 1;
    }

    private void NavigateBack()
    {
        // 对象历史优先：刚在结构树或对象检索里跳过去，后退应该先回到上一个对象，
        // 对象历史走完了再退回编辑器光标位置。
        if (SharedObjectHistory.Instance.GoBack(out ObjectTarget? target) && target is not null)
        {
            _ = OpenTableDocumentAsync(target.Schema, target.Name);
            SetStatus("对象导航后退：" + target.Qualified);
            return;
        }

        if (_navIndex <= 0)
        {
            SetStatus("没有更早的导航位置");
            return;
        }

        _navIndex--;
        ApplyNavigationPoint(_navPoints[_navIndex]);
    }

    private void NavigateForward()
    {
        if (SharedObjectHistory.Instance.GoForward(out ObjectTarget? target) && target is not null)
        {
            _ = OpenTableDocumentAsync(target.Schema, target.Name);
            SetStatus("对象导航前进：" + target.Qualified);
            return;
        }

        if (_navIndex < 0 || _navIndex >= _navPoints.Count - 1)
        {
            SetStatus("没有更晚的导航位置");
            return;
        }

        _navIndex++;
        ApplyNavigationPoint(_navPoints[_navIndex]);
    }

    private void ApplyNavigationPoint((QueryDocument Doc, int Line, int Column) point)
    {
        var index = _docOrder.IndexOf(point.Doc);
        if (index < 0)
        {
            return;
        }

        if (_docTabs.SelectedIndex != index)
        {
            ShowDocument(index);
        }

        _navRestoring = true;
        try
        {
            var line = Math.Clamp(point.Line, 1, _editor.Document.LineCount);
            _editor.TextArea.Caret.Line = line;
            _editor.TextArea.Caret.Column = Math.Clamp(point.Column, 1,
                _editor.Document.GetLineByNumber(line).Length + 1);
            _navGuardOffset = _editor.TextArea.Caret.Offset;
            _navGuardLine = _editor.TextArea.Caret.Line;
            _editor.TextArea.Caret.BringCaretToView();
            _editor.Focus();
        }
        finally
        {
            _navRestoring = false;
        }

        SetStatus(DocumentTitle(point.Doc) + " · 第 " + point.Line + " 行");
    }

    private void ShowNavigationHistory()
    {
        var text = _navPoints.Count == 0
            ? "还没有导航记录。在编辑器里移动光标或切换页签后会自动记录。"
            : string.Join(Environment.NewLine, _navPoints.Select((point, index) =>
                (index == _navIndex ? "→ " : "  ") + DocumentTitle(point.Doc) + " : 第 " + point.Line + " 行"));
        _ = new InfoWindow("导航历史", _navPoints.Count + " 个位置", text).ShowDialog(this);
    }

    private void ClearNavigationHistory()
    {
        _navPoints.Clear();
        _navIndex = -1;
        SetStatus("导航历史已清除");
    }

    private void GoToLastEdit()
    {
        if (_lastEdit is not { } edit)
        {
            SetStatus("还没有编辑记录");
            return;
        }

        if (edit.Doc is not null)
        {
            var index = _docOrder.IndexOf(edit.Doc);
            if (index >= 0 && _docTabs.SelectedIndex != index)
            {
                ShowDocument(index);
            }
        }

        _navRestoring = true;
        try
        {
            _editor.TextArea.Caret.Offset = Math.Clamp(edit.Offset, 0, _editor.Document.TextLength);
            _navGuardOffset = _editor.TextArea.Caret.Offset;
            _navGuardLine = _editor.TextArea.Caret.Line;
            _editor.TextArea.Caret.BringCaretToView();
            _editor.Focus();
        }
        finally
        {
            _navRestoring = false;
        }

        SetStatus("已回到上次编辑位置");
    }

    private async Task RunSqlInNewTabAsync(string sql)
    {
        AddQueryTab();
        SetSql(sql);
        SetStatus("已生成反向引用查询，执行中");
        await ExecuteAsync();
    }

    /// <summary>重命名当前查询页签；表页签名称跟表走，不在这里改。</summary>
    private async Task RenameActiveTabAsync()
    {
        if (_activeQuery is null)
        {
            SetStatus(CurrentTableDoc is null ? "没有活动页签" : "表页签名称跟表名走，不能单独改名", error: true);
            return;
        }

        var name = await PromptWindow.ShowAsync(
            this,
            "重命名页签",
            "页签名称",
            _activeQuery.Title,
            "确定",
            "只改页签显示名，不影响文件与 SQL。");
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        _activeQuery.Title = name.Trim();
        if (_activeQuery.HeaderText is { } label)
        {
            label.Text = _activeQuery.Title;
        }

        SetStatus("页签已重命名为 " + _activeQuery.Title);
    }

    private void GoToFirstDocument()
    {
        if (_docOrder.Count > 0)
        {
            ShowDocument(0);
        }
    }

    private void GoToLastDocument()
    {
        if (_docOrder.Count > 0)
        {
            ShowDocument(_docOrder.Count - 1);
        }
    }

    private void GoToDocumentNumber(int number)
    {
        if (number >= 1 && number <= _docOrder.Count)
        {
            ShowDocument(number - 1);
        }
    }

    private void CycleModifiedDocument(int delta)
    {
        if (_docOrder.Count < 2)
        {
            return;
        }

        var start = _docTabs.SelectedIndex;
        for (var step = 1; step <= _docOrder.Count; step++)
        {
            var index = (start + delta * step + _docOrder.Count * 2) % _docOrder.Count;
            if (IsDocumentModified(_docOrder[index]))
            {
                ShowDocument(index);
                return;
            }
        }

        SetStatus("没有其他修改过的页");
    }

    private void MoveCurrentDocument(int delta)
    {
        var from = _docTabs.SelectedIndex;
        var to = from + delta;
        if (from < 0 || to < 0 || to >= _docOrder.Count)
        {
            return;
        }

        var doc = _docOrder[from];
        _docOrder.RemoveAt(from);
        _docOrder.Insert(to, doc);
        _docTabs.Move(from, to);
        ShowDocument(to);
    }

    private async Task RenameCurrentDocumentAsync()
    {
        if (_activeQuery is not { } doc)
        {
            SetStatus("当前页签不能重命名", error: true);
            return;
        }

        var title = await PromptWindow.ShowAsync(this, "重命名页签", "页签标题", doc.Title, "重命名");
        if (string.IsNullOrWhiteSpace(title))
        {
            return;
        }

        doc.Title = title.Trim();
        RefreshQueryHeader(doc);
        SetStatus("页签已重命名");
    }

    private void MoveCurrentDocumentToEdge(bool last)
    {
        var from = _docTabs.SelectedIndex;
        if (from < 0 || _docOrder.Count == 0)
        {
            return;
        }

        MoveCurrentDocument(last ? _docOrder.Count - 1 - from : -from);
    }

    private void PinAllDocuments(bool pinned)
    {
        var count = 0;
        foreach (var doc in _docOrder.OfType<QueryDocument>())
        {
            if (doc.Pinned != pinned)
            {
                doc.Pinned = pinned;
                RefreshQueryHeader(doc);
                count++;
            }
        }

        SetStatus(count == 0 ? "没有需要变更的页签" : (pinned ? "已固定 " : "已取消固定 ") + count + " 个页签");
    }

    private void CloseDuplicateDocuments()
    {
        var firstIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < _docOrder.Count; index++)
        {
            var title = DocumentTitle(_docOrder[index]);
            if (title.Length > 0)
            {
                firstIndex.TryAdd(title, index);
            }
        }

        var active = _activeQuery;
        var closed = 0;
        for (var index = _docOrder.Count - 1; index >= 0; index--)
        {
            var doc = _docOrder[index];
            var title = DocumentTitle(doc);
            if (title.Length == 0
                || ReferenceEquals(doc, active)
                || doc is QueryDocument { Pinned: true }
                || IsDocumentModified(doc)
                || !firstIndex.TryGetValue(title, out var first)
                || first == index)
            {
                continue;
            }

            CloseDocument(index);
            closed++;
        }

        SetStatus(closed == 0 ? "没有可关闭的重复页" : "已关闭 " + closed + " 个重复页");
    }

    private static string DocumentTitle(object doc) => doc switch
    {
        QueryDocument query => query.Title,
        TableDocument table => table.Table,
        _ => string.Empty,
    };

    private void SortDocumentsByTitle()
    {
        if (_docOrder.Count < 2)
        {
            return;
        }

        var ordered = _docOrder
            .Select((doc, index) => (Doc: doc, Index: index, Title: DocumentTitle(doc)))
            .OrderBy(item => item.Title, StringComparer.OrdinalIgnoreCase)
            .Select(static item => item.Doc)
            .ToList();
        for (var target = 0; target < ordered.Count; target++)
        {
            var current = _docOrder.IndexOf(ordered[target]);
            if (current != target)
            {
                MoveDocument(current, target);
            }
        }

        var active = _activeQuery is not null ? _docOrder.IndexOf(_activeQuery) : 0;
        ShowDocument(Math.Clamp(active, 0, _docOrder.Count - 1));
        SetStatus("已按标题排序页签");
    }

    private void MoveDocument(int from, int to)
    {
        if (from < 0 || from >= _docOrder.Count || to < 0 || to >= _docOrder.Count || from == to)
        {
            return;
        }

        var doc = _docOrder[from];
        _docOrder.RemoveAt(from);
        _docOrder.Insert(to, doc);
        _docTabs.Move(from, to);
    }

    private void CloseDocumentsToRight()
    {
        var current = _docTabs.SelectedIndex;
        if (current < 0 || current >= _docOrder.Count - 1)
        {
            return;
        }

        for (var index = _docOrder.Count - 1; index > current; index--)
        {
            CloseDocument(index);
        }

        ShowDocument(current);
    }

    private void CloseDocumentsToLeft()
    {
        var current = _docTabs.SelectedIndex;
        if (current <= 0)
        {
            return;
        }

        for (var index = current - 1; index >= 0; index--)
        {
            if (_docOrder[index] is not QueryDocument { Pinned: true })
            {
                CloseDocument(index);
            }
        }

        var active = _activeQuery is not null ? _docOrder.IndexOf(_activeQuery) : _docTabs.SelectedIndex;
        ShowDocument(Math.Clamp(active, 0, _docOrder.Count - 1));
    }

    /// <summary>关闭除当前页外所有未修改的页，未命名空白页也算未修改。</summary>
    private void CloseUnmodifiedDocuments()
    {
        var keep = _activeQuery ?? (_docTabs.SelectedIndex >= 0 && _docTabs.SelectedIndex < _docOrder.Count
            ? _docOrder[_docTabs.SelectedIndex]
            : null);
        var closed = 0;
        for (var index = _docOrder.Count - 1; index >= 0; index--)
        {
            var doc = _docOrder[index];
            if (ReferenceEquals(doc, keep) || doc is QueryDocument { Pinned: true } || IsDocumentModified(doc))
            {
                continue;
            }

            CloseDocument(index);
            closed++;
        }

        SetStatus(closed == 0 ? "没有可关闭的未修改页" : "已关闭 " + closed + " 个未修改页");
    }

    private bool IsDocumentModified(object document)
    {
        if (document is not QueryDocument query)
        {
            return true;
        }

        if (ReferenceEquals(query, _activeQuery))
        {
            return HasUnsavedChanges;
        }

        return !string.Equals(query.Text, query.SavedText, StringComparison.Ordinal);
    }

    private void TogglePinnedDocument()
    {
        if (_activeQuery is not { } doc)
        {
            SetStatus("当前页签不可固定");
            return;
        }

        doc.Pinned = !doc.Pinned;
        RefreshQueryHeader(doc);
        SetStatus(doc.Pinned ? "已固定页签" : "已取消固定");
    }

    private async Task CopyTabTitleAsync()
    {
        var title = _activeQuery?.Title
                    ?? (_docTabs.SelectedIndex >= 0 && _docTabs.SelectedIndex < _docOrder.Count
                        ? _docOrder[_docTabs.SelectedIndex] switch
                        {
                            QueryDocument query => query.Title,
                            TableDocument table => table.Table,
                            _ => string.Empty,
                        }
                        : string.Empty);
        if (string.IsNullOrEmpty(title))
        {
            SetStatus("当前没有页签");
            return;
        }

        var copied = await ClipboardText.SetAsync(this, title);
        SetStatus(copied ? "已复制页签标题" : "复制失败：剪贴板不可用", error: !copied);
    }

    /// <summary>关页签：数据页连控件一起撤掉；最后一个也允许关，关完显示空态。</summary>
    private void CloseDocument(int index)
    {
        if (index < 0 || index >= _docOrder.Count)
        {
            return;
        }

        var doc = _docOrder[index];
        if (doc is QueryDocument query)
        {
            if (ReferenceEquals(query, _activeQuery))
            {
                StashActiveQuery();
                _activeQuery = null;
            }

            RememberClosedDocument(query);
            _queryDocs.Remove(query);
        }
        else if (doc is TableDocument table)
        {
            table.Release();
            _tableDocs.Remove(table);
            _docHost.Children.Remove(table);
        }

        _docOrder.RemoveAt(index);
        _docTabs.Remove(index);

        if (_docOrder.Count == 0)
        {
            ShowEmptyState();
            return;
        }

        ShowDocument(Math.Clamp(index, 0, _docOrder.Count - 1));
    }

    /// <summary>关闭除当前页之外的所有页；当前页保持不动。</summary>
    private void CloseOtherDocuments()
    {
        var keepIndex = _activeQuery is not null ? _docOrder.IndexOf(_activeQuery) : _docTabs.SelectedIndex;
        if (keepIndex < 0 || keepIndex >= _docOrder.Count || _docOrder.Count <= 1)
        {
            return;
        }

        var keep = _docOrder[keepIndex];
        for (var index = _docOrder.Count - 1; index >= 0; index--)
        {
            if (!ReferenceEquals(_docOrder[index], keep) && _docOrder[index] is not QueryDocument { Pinned: true })
            {
                CloseDocument(index);
            }
        }

        var newIndex = _docOrder.IndexOf(keep);
        if (newIndex >= 0)
        {
            ShowDocument(newIndex);
        }
    }

    /// <summary>关闭全部文档，留下空态。</summary>
    private void CloseAllDocuments()
    {
        while (true)
        {
            var index = -1;
            for (var candidate = _docOrder.Count - 1; candidate >= 0; candidate--)
            {
                if (_docOrder[candidate] is not QueryDocument { Pinned: true })
                {
                    index = candidate;
                    break;
                }
            }

            if (index < 0)
            {
                break;
            }

            CloseDocument(index);
        }
    }

    /// <summary>自检：开三个查询页，关闭其他页后只留当前页，再全部关闭。</summary>
    internal string DebugCloseTabs()
    {
        AddQueryTab();
        AddQueryTab();
        var before = _docOrder.Count;
        CloseOtherDocuments();
        var afterOther = _docOrder.Count;
        CloseAllDocuments();
        var afterAll = _docOrder.Count;
        AddQueryTab();
        return "BEFORE=" + before + " OTHER=" + afterOther + " ALL=" + afterAll;
    }

    /// <summary>自检：页签循环、关闭右侧、关到空后恢复。</summary>
    internal string DebugTabNavigation()
    {
        AddQueryTab();
        AddQueryTab();
        var before = _docOrder.Count;
        ShowDocument(0);
        CycleDocument(1);
        var next = _docTabs.SelectedIndex;
        ShowDocument(0);
        CloseDocumentsToRight();
        var right = _docOrder.Count;
        CloseDocument(0);
        var all = _docOrder.Count;
        ReopenClosedDocument();
        var reopened = _docOrder.Count;
        return "BEFORE=" + before + " NEXT=" + next + " RIGHT=" + right + " ALL=" + all + " REOPEN=" + reopened;
    }

    /// <summary>一个页签都不剩时，把编辑器和结果区都收起来，只留空态提示。</summary>
    private void ShowEmptyState()
    {
        if (_queryDoc is not null)
        {
            _queryDoc.IsVisible = false;
        }

        foreach (var table in _tableDocs)
        {
            table.IsVisible = false;
        }

        if (_resultPanel is not null)
        {
            _resultPanel.IsVisible = false;
        }

        if (_resultSplitter is not null)
        {
            _resultSplitter.IsVisible = false;
        }

        if (_emptyDoc is not null)
        {
            _emptyDoc.IsVisible = true;
        }

        SetStatus("没有打开的查询");
    }

    /// <summary>切回当前查询页；一个页签都没有时开一个新的。</summary>
    private void ShowQueryEditor()
    {
        if (_docOrder.Count == 0)
        {
            AddQueryTab();
            return;
        }

        var index = _activeQuery is null ? 0 : _docOrder.IndexOf(_activeQuery);
        ShowDocument(index < 0 ? 0 : index);
    }

    /// <summary>当前页签对应的数据页，不是数据页则为空。</summary>
    internal TableDocument? CurrentTableDoc
    {
        get
        {
            var index = _docTabs.SelectedIndex;
            return index >= 0 && index < _docOrder.Count ? _docOrder[index] as TableDocument : null;
        }
    }

    /// <summary>自检回读：当前打开的页签总数。</summary>
    internal int DocumentCountForTest => _docOrder.Count;

    /// <summary>自检回读：当前查询页签标题。</summary>
    internal string ActiveQueryTitleForTest => _activeQuery?.Title ?? string.Empty;

    /// <summary>自检回读：当前编辑器文本。</summary>
    internal string ActiveQueryTextForTest => _editor.Text ?? string.Empty;

    /// <summary>自检回读：当前会话是否处于已连接状态。</summary>
    internal bool SessionConnectedForTest => _session is not null;

    /// <summary>把定义放进新查询页，不执行。</summary>
    private void OpenDdlInTab(string ddl)
    {
        AddQueryTab();
        _editor.Document.Replace(0, _editor.Document.TextLength, ddl);
        _editor.TextArea.Caret.Offset = _editor.Document.TextLength;
        _editor.Focus();
        SetStatus("定义已放入新标签页");
    }

    /// <summary>自检用：关掉全部页签，验证空态。</summary>
    internal void CloseAllDocumentsForTest()
    {
        while (_docOrder.Count > 0)
        {
            CloseDocument(_docOrder.Count - 1);
        }

        Console.WriteLine("DOCS=0 EMPTY=" + (_emptyDoc?.IsVisible == true));
    }
}
